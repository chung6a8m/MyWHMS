using System.Data;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

public enum InventoryDocumentState : byte
{
    Draft = 1,
    Confirmed = 2,
    Posted = 3,
    Cancelled = 4,
    Reversed = 5
}

public sealed record InventoryDocumentDraft(string DocumentType, DateOnly DocumentDate, IReadOnlyList<InventoryDocumentLine> Lines,
    long? DependsOnDocumentId = null, string? NegativeAdjustmentReason = null);

public sealed record InventoryDocumentLine(long LineId, int WarehouseId, int ProductId, int UnitMeasureId, decimal Quantity,
    decimal? AcquisitionUnitCost = null, ReservationUse? Reservation = null, long? OriginalLedgerId = null);

public sealed record InventoryDocumentResult(long Id, long Revision, InventoryDocumentState State, Guid? OperationId = null,
    bool Replayed = false);

/// <summary>Runs stock document commands in the caller's active Serenity transaction.</summary>
public sealed class InventoryDocuments(IRequestContext context, TimeProvider? clock = null)
{
    internal const string TransferDispatchType = "TransferOut";
    internal const string TransferReceiptType = "TransferIn";
    internal const string PositiveAdjustmentType = "PositiveAdjustment";
    internal const string ScrappingType = "Scrapping";
    internal const string StockCountVarianceType = "StockCountVariance";
    private const decimal MaxQuantityOrCost = 9999999999999.999999m;

    public InventoryDocumentResult Create(IUnitOfWork unitOfWork, InventoryDocumentDraft draft) =>
        Create(unitOfWork, draft, usesAcquisitionAmounts: false);

    internal InventoryDocumentResult CreateAmountReceipt(IUnitOfWork unitOfWork, InventoryDocumentDraft draft) =>
        Create(unitOfWork, draft, usesAcquisitionAmounts: true);

    private InventoryDocumentResult Create(IUnitOfWork unitOfWork, InventoryDocumentDraft draft, bool usesAcquisitionAmounts)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        context.Permissions.ValidatePermission(WarehousePermissionKeys.Create, context.Localizer);
        draft = ValidateDraft(draft);
        if (usesAcquisitionAmounts)
            ValidateAmountReceiptDraft(draft);
        if (draft.DependsOnDocumentId is long parent)
            LockDocument(connection, parent);
        var warehouses = draft.Lines.Select(line => line.WarehouseId).Concat(DependencyWarehouses(connection, draft.DependsOnDocumentId));
        Authorize(unitOfWork, WarehousePermissionKeys.Create, warehouses);
        ValidateLineReferences(connection, draft.Lines);

        long id = 0;
        InventoryWrites.Atomic(connection, "InventoryDocCreate", () =>
        {
            id = InsertDocument(connection, draft.DocumentType, draft.DocumentDate, draft.DependsOnDocumentId,
                draft.NegativeAdjustmentReason, usesAcquisitionAmounts);
            InsertLines(connection, id, draft.Lines);
        });
        return new(id, 1, InventoryDocumentState.Draft);
    }

    internal InventoryDocumentResult CreateTransferReceipt(IUnitOfWork uow, long dispatchId, int destinationWarehouseId,
        DateOnly documentDate)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        context.Permissions.ValidatePermission(WarehousePermissionKeys.Post, context.Localizer);
        ValidateId(dispatchId);
        if (documentDate == default || destinationWarehouseId <= 0)
            throw InvalidDocument();

        LockDocument(connection, dispatchId);
        var sourceWarehouses = DocumentWarehouses(connection, dispatchId);
        Authorize(uow, WarehousePermissionKeys.Post, sourceWarehouses.Append(destinationWarehouseId));
        var dispatch = ReadDocument(connection, dispatchId);
        if (dispatch.DocumentType != TransferDispatchType || dispatch.Status != InventoryDocumentState.Posted ||
            dispatch.PostedOperationId is null || dispatch.ConfirmedCurrency is null || sourceWarehouses.Length != 1 ||
            sourceWarehouses[0] == destinationWarehouseId || connection.Query<int>("""
                SELECT TOP (1) 1 FROM dbo.InventoryDocument
                WHERE DependsOnDocumentId = @dispatchId AND DocumentType = 'TransferIn' AND State <= 3;
                """, new { dispatchId }).Any())
            throw InvalidDependency();

        long id = 0;
        InventoryWrites.Atomic(connection, "InventoryTransferReceipt", () =>
        {
            id = InsertDocument(connection, TransferReceiptType, documentDate, dispatchId, negativeAdjustmentReason: null,
                usesAcquisitionAmounts: true);
            connection.Execute("""
                INSERT dbo.InventoryDocumentLine (DocumentId, LineId, WarehouseId, ProductId, UnitMeasureId, Quantity,
                    SnapshotBaseUnitMeasureId, SnapshotFactor, SnapshotBaseQuantity)
                SELECT @id, LineId, @destinationWarehouseId, ProductId, UnitMeasureId, Quantity,
                    SnapshotBaseUnitMeasureId, SnapshotFactor, SnapshotBaseQuantity
                FROM dbo.InventoryDocumentLine WHERE DocumentId = @dispatchId;
                """, new { id, dispatchId, destinationWarehouseId });
            Advance(connection, ReadDocument(connection, id), InventoryDocumentState.Confirmed,
                confirmedCurrency: dispatch.ConfirmedCurrency);
        });
        return new(id, 2, InventoryDocumentState.Confirmed);
    }

    public InventoryDocumentResult Update(IUnitOfWork unitOfWork, long id, long revision, InventoryDocumentDraft draft)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        context.Permissions.ValidatePermission(WarehousePermissionKeys.Update, context.Localizer);
        ValidateId(id);
        draft = ValidateDraft(draft);
        if (draft.DependsOnDocumentId >= id)
            throw InvalidDependency();

        var document = LockAndAuthorize(unitOfWork, connection, id, WarehousePermissionKeys.Update, draft);
        RequireTransition(document, revision, InventoryDocumentState.Draft);
        if (document.DocumentType == TransferReceiptType || (document.DocumentType != draft.DocumentType &&
            (IsStandaloneDraftType(document.DocumentType) || IsStandaloneDraftType(draft.DocumentType))))
            throw InvalidDocument();
        if (document.UsesAcquisitionAmounts)
            ValidateAmountReceiptDraft(draft);
        ValidateLineReferences(connection, draft.Lines);

        InventoryWrites.Atomic(connection, "InventoryDocUpdate", () =>
        {
            var updated = connection.Execute("""
                UPDATE dbo.InventoryDocument SET DocumentType = @DocumentType, DocumentDate = @DocumentDate,
                    Revision = Revision + 1, DependsOnDocumentId = @DependsOnDocumentId, NegativeAdjustmentReason = @NegativeAdjustmentReason
                WHERE Id = @id AND Revision = @revision AND State = @state;
                """, new { id, revision, document.State, draft.DocumentType, DocumentDate = draft.DocumentDate.ToDateTime(TimeOnly.MinValue),
                    draft.DependsOnDocumentId, draft.NegativeAdjustmentReason });
            if (updated != 1)
                throw RevisionConflict();
            connection.Execute("DELETE dbo.InventoryDocumentLine WHERE DocumentId = @id;", new { id });
            InsertLines(connection, id, draft.Lines);
        });
        return new(id, revision + 1, InventoryDocumentState.Draft);
    }

    public InventoryDocumentResult Confirm(IUnitOfWork unitOfWork, long id, long revision) =>
        Confirm(unitOfWork, id, revision, useSourceUnits: false);

    internal InventoryDocumentResult ConfirmReturn(IUnitOfWork unitOfWork, long id, long revision) =>
        Confirm(unitOfWork, id, revision, useSourceUnits: true);

    private InventoryDocumentResult Confirm(IUnitOfWork unitOfWork, long id, long revision, bool useSourceUnits)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        var document = LockAndAuthorize(unitOfWork, connection, id, WarehousePermissionKeys.Confirm);
        RequireTransition(document, revision, InventoryDocumentState.Draft);
        var lines = ReadLines(connection, id);
        ValidateConfirmLines(document, lines);
        var sourceUnits = useSourceUnits ? ReadReturnSourceUnits(connection, document) : null;
        var company = InventoryMasterData.LockCompany(connection);
        var snapshots = new List<(long LineId, ProductUnitSnapshot Snapshot)>(lines.Length);
        foreach (var product in lines.GroupBy(line => line.ProductId).OrderBy(group => group.Key))
        {
            if (InventoryMasterData.LockProduct(connection, product.Key) is not { Physical: true })
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            foreach (var line in product)
                snapshots.Add((line.LineId, sourceUnits is null
                    ? ProductUnitSnapshots.Capture(unitOfWork, line.ProductId, line.UnitMeasureId, line.Quantity, context.Localizer)
                    : ReturnSnapshot(line, sourceUnits)));
        }

        InventoryWrites.Atomic(connection, "InventoryDocConfirm", () =>
        {
            foreach (var (lineId, snapshot) in snapshots)
            {
                var updated = connection.Execute("""
                    UPDATE dbo.InventoryDocumentLine SET SnapshotBaseUnitMeasureId = @BaseUnitMeasureId,
                        SnapshotFactor = @ConversionFactor, SnapshotBaseQuantity = @BaseQuantity
                    WHERE DocumentId = @id AND LineId = @lineId;
                    """, new { id, lineId, snapshot.BaseUnitMeasureId, snapshot.ConversionFactor, snapshot.BaseQuantity });
                if (updated != 1)
                    throw RevisionConflict();
            }
            Advance(connection, document, InventoryDocumentState.Confirmed, confirmedCurrency: company.BaseCurrency);
        });
        return new(id, revision + 1, InventoryDocumentState.Confirmed);
    }

    private Dictionary<long, ReturnSourceUnit> ReadReturnSourceUnits(IDbConnection connection, DocumentHeader document)
    {
        if (document.DependsOnDocumentId is not long sourceId)
            throw InvalidDependency();

        return connection.Query<ReturnSourceUnit>("""
            SELECT ledger.Id AS LedgerId, line.WarehouseId, line.ProductId, line.UnitMeasureId,
                line.SnapshotBaseUnitMeasureId AS BaseUnitMeasureId, line.SnapshotFactor AS Factor
            FROM dbo.InventoryDocument AS source
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = source.Id
            JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = source.PostedOperationId AND ledger.LineId = line.LineId
            WHERE source.Id = @sourceId AND source.State = 3 AND line.SnapshotBaseUnitMeasureId IS NOT NULL
                AND line.SnapshotFactor IS NOT NULL;
            """, new { sourceId }).ToDictionary(unit => unit.LedgerId);
    }

    private ProductUnitSnapshot ReturnSnapshot(StoredLine line, Dictionary<long, ReturnSourceUnit> sourceUnits)
    {
        if (line.OriginalLedgerId is not long ledgerId || !sourceUnits.TryGetValue(ledgerId, out var source) ||
            line.WarehouseId != source.WarehouseId || line.ProductId != source.ProductId ||
            (line.UnitMeasureId != source.UnitMeasureId && line.UnitMeasureId != source.BaseUnitMeasureId))
            throw InvalidDependency();

        return ProductUnitSnapshots.FromFrozenFactor(line.Quantity, line.UnitMeasureId, source.BaseUnitMeasureId,
            line.UnitMeasureId == source.BaseUnitMeasureId ? 1m : source.Factor, context.Localizer);
    }

    public InventoryDocumentResult Cancel(IUnitOfWork unitOfWork, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        var document = LockAndAuthorize(unitOfWork, connection, id, WarehousePermissionKeys.Cancel);
        RequireTransition(document, revision, InventoryDocumentState.Draft, InventoryDocumentState.Confirmed);
        Advance(connection, document, InventoryDocumentState.Cancelled);
        return new(id, revision + 1, InventoryDocumentState.Cancelled);
    }

    public InventoryDocumentResult Post(IUnitOfWork unitOfWork, long id, long revision, Guid operationId) =>
        Post(unitOfWork, id, revision, operationId, amountDocumentType: null);

    internal InventoryDocumentResult PostAmountReceipt(IUnitOfWork unitOfWork, long id, long revision, Guid operationId,
        Func<IReadOnlyDictionary<long, decimal>> allocate)
    {
        ArgumentNullException.ThrowIfNull(allocate);
        return Post(unitOfWork, id, revision, operationId, "GoodsReceive", allocate);
    }

    internal InventoryDocumentResult PostTransferReceipt(IUnitOfWork uow, long id, long revision, Guid operationId) =>
        Post(uow, id, revision, operationId, TransferReceiptType);

    internal InventoryDocumentResult PostStockCountVariance(IUnitOfWork uow, DateOnly date, string expectedCurrency,
        IReadOnlyList<QuantityMovement> movements, Guid operationId)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        context.Permissions.ValidatePermission(WarehousePermissionKeys.Post, context.Localizer);
        var lines = movements?.ToArray();
        if (date == default || expectedCurrency is not { Length: 3 } || operationId == Guid.Empty ||
            lines is not { Length: > 0 } || !QuantityPosting.ValidCountVarianceMovements(lines))
            throw InvalidDocument();

        var warehouses = lines.Select(line => line.WarehouseId).Distinct().Order().ToArray();
        Authorize(uow, WarehousePermissionKeys.Post, warehouses);
        InventoryOperationIdentity.Lock(connection, operationId, context.Localizer);
        NegativeStockPolicy.LockForPosting(connection, warehouses, context.Localizer);
        var company = InventoryMasterData.LockCompany(connection);
        if (company.BaseCurrency != expectedCurrency)
            throw Error(nameof(InventoryTexts.InventoryCurrencyMismatch), InventoryTexts.InventoryCurrencyMismatch);
        foreach (var product in lines.GroupBy(line => line.ProductId).OrderBy(group => group.Key))
        {
            if (InventoryMasterData.LockProduct(connection, product.Key) is not { Physical: true } identity)
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            if (product.Any(line => line.BaseUnitMeasureId != identity.BaseUnitMeasureId))
                throw Error(nameof(InventoryTexts.InventoryBaseUnitMismatch), InventoryTexts.InventoryBaseUnitMismatch);
        }

        long id = 0;
        InventoryWrites.Atomic(connection, "InventoryDocCountVariance", () =>
        {
            id = InsertDocument(connection, StockCountVarianceType, date, dependsOnDocumentId: null,
                negativeAdjustmentReason: null, usesAcquisitionAmounts: false);
            LockDocument(connection, id);
            foreach (var line in lines.OrderBy(line => line.LineId))
            {
                connection.Execute("""
                    INSERT dbo.InventoryDocumentLine (DocumentId, LineId, WarehouseId, ProductId, UnitMeasureId, Quantity, AcquisitionUnitCost,
                        SnapshotBaseUnitMeasureId, SnapshotFactor, SnapshotBaseQuantity)
                    VALUES (@id, @LineId, @WarehouseId, @ProductId, @BaseUnitMeasureId, ABS(@QuantityDelta),
                        @AcquisitionUnitCost, @BaseUnitMeasureId, 1, ABS(@QuantityDelta));

                    INSERT dbo.InventoryDocumentCountVariance (DocumentId, LineId, QuantityDelta, AcquisitionAmount)
                    VALUES (@id, @LineId, @QuantityDelta, @AcquisitionAmount);
                    """, new { id, line.LineId, line.WarehouseId, line.ProductId, line.BaseUnitMeasureId, line.QuantityDelta,
                        line.AcquisitionUnitCost, line.AcquisitionAmount });
            }
            Advance(connection, ReadDocument(connection, id), InventoryDocumentState.Confirmed, confirmedCurrency: expectedCurrency);
            new QuantityPosting(context, clock).PostDocument(uow,
                new(operationId, StockCountVarianceType, id, date, lines, ExpectedBaseCurrency: expectedCurrency));
            Advance(connection, ReadDocument(connection, id), InventoryDocumentState.Posted, postedOperationId: operationId);
        });
        return new(id, 3, InventoryDocumentState.Posted, operationId);
    }

    private InventoryDocumentResult Post(IUnitOfWork unitOfWork, long id, long revision, Guid operationId,
        string? amountDocumentType, Func<IReadOnlyDictionary<long, decimal>>? allocate = null)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ValidateCommandId(id, operationId);
        var document = LockAndAuthorize(unitOfWork, connection, id, WarehousePermissionKeys.Post);
        if (document.DocumentType == StockCountVarianceType || document.UsesAcquisitionAmounts != (amountDocumentType is not null) ||
            (amountDocumentType is not null && document.DocumentType != amountDocumentType))
            throw InvalidDocument();

        InventoryOperationIdentity.Lock(connection, operationId, context.Localizer);
        if (document.PostedOperationId is Guid postedOperationId)
        {
            if (postedOperationId != operationId)
                throw ReplayConflict();
            // Reversal is the only transition after posting and advances the revision exactly once.
            var postedRevision = document.Status == InventoryDocumentState.Reversed ? document.Revision - 1 : document.Revision;
            if (revision != postedRevision - 1)
                throw RevisionConflict();
            return new(id, postedRevision, InventoryDocumentState.Posted, operationId, Replayed: true);
        }

        if (InventoryOperationIdentity.IsBound(connection, operationId))
            throw ReplayConflict();
        RequireTransition(document, revision, InventoryDocumentState.Confirmed);
        if (document.DependsOnDocumentId is long dependencyId && ReadDocument(connection, dependencyId).Status != InventoryDocumentState.Posted)
            throw InvalidDependency();
        if (document.ConfirmedCurrency is null)
            throw SnapshotMissing();

        var movements = ReadLines(connection, id).Select(line => FrozenMovement(document.DocumentType, line)).ToArray();
        InventoryWrites.Atomic(connection, "InventoryDocPost", () =>
        {
            if (document.UsesAcquisitionAmounts)
            {
                var amounts = allocate is not null ? allocate() : ReadTransferAmounts(connection, document);
                if (amounts is null || amounts.Count != movements.Length)
                    throw InvalidDocument();
                for (var index = 0; index < movements.Length; index++)
                {
                    var movement = movements[index];
                    if (!amounts.TryGetValue(movement.LineId, out var amount))
                        throw InvalidDocument();
                    movements[index] = movement with { AcquisitionAmount = amount };
                }
            }
            var request = new QuantityPost(operationId, document.DocumentType, id, DateOnly.FromDateTime(document.DocumentDate),
                movements, document.NegativeAdjustmentReason, ExpectedBaseCurrency: document.ConfirmedCurrency);
            new QuantityPosting(context, clock).PostDocument(unitOfWork, request);
            if (document.UsesAcquisitionAmounts)
                foreach (var movement in movements)
                    connection.Execute("""
                        INSERT dbo.InventoryDocumentReceiptAmount (DocumentId, LineId, Amount) VALUES (@id, @LineId, @AcquisitionAmount);
                        """, new { id, movement.LineId, movement.AcquisitionAmount });
            Advance(connection, document, InventoryDocumentState.Posted, postedOperationId: operationId);
        });
        return new(id, revision + 1, InventoryDocumentState.Posted, operationId);
    }

    private static IReadOnlyDictionary<long, decimal> ReadTransferAmounts(IDbConnection connection, DocumentHeader document) =>
        connection.Query<TransferAmount>("""
            SELECT movement.LineId, -movement.ValueDelta AS Amount FROM dbo.InventoryDocument AS dispatch
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = dispatch.PostedOperationId
            WHERE dispatch.Id = @DependsOnDocumentId AND dispatch.State = 3 AND dispatch.DocumentType = 'TransferOut'
                AND movement.ValueDelta <= 0;
            """, new { document.DependsOnDocumentId }).ToDictionary(line => line.LineId, line => line.Amount);

    public InventoryDocumentResult Reverse(IUnitOfWork unitOfWork, long id, long revision, Guid operationId, string reason)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ValidateCommandId(id, operationId);
        var document = LockAndAuthorize(unitOfWork, connection, id, WarehousePermissionKeys.Reverse);
        InventoryOperationIdentity.Lock(connection, operationId, context.Localizer);
        var replayed = document.Status == InventoryDocumentState.Reversed;
        if (replayed)
        {
            if (document.ReversalOperationId != operationId)
                throw ReplayConflict();
            if (revision != document.Revision - 1)
                throw RevisionConflict();
        }
        else
        {
            if (InventoryOperationIdentity.IsBound(connection, operationId))
                throw ReplayConflict();
            RequireTransition(document, revision, InventoryDocumentState.Posted);
        }
        if (document.PostedOperationId is not Guid originalOperationId)
            throw SnapshotMissing();

        InventoryWrites.Atomic(connection, "InventoryDocReverse", () =>
        {
            new InventoryReversals(context, clock).Reverse(unitOfWork, originalOperationId, operationId, id, reason);
            if (!replayed)
                Advance(connection, document, InventoryDocumentState.Reversed, reversalOperationId: operationId);
        });
        return new(id, replayed ? document.Revision : revision + 1, InventoryDocumentState.Reversed, operationId, replayed);
    }

    internal string InspectCommercialOperation(IUnitOfWork uow, long id, long revision, Guid operationId, string? reason,
        bool reverse, bool orderOpen)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        ValidateCommandId(id, operationId);
        var document = LockAndAuthorize(uow, connection, id, reverse ? WarehousePermissionKeys.Reverse : WarehousePermissionKeys.Post);
        InventoryOperationIdentity.Lock(connection, operationId, context.Localizer, shared: true);
        var boundId = reverse ? document.ReversalOperationId : document.PostedOperationId;
        if (boundId is null)
        {
            var eligibleState = reverse ? InventoryDocumentState.Posted : InventoryDocumentState.Confirmed;
            return orderOpen && document.Revision == revision && document.Status == eligibleState &&
                !InventoryOperationIdentity.IsBound(connection, operationId) ? "Unknown" : "Conflicted";
        }

        var inputRevision = document.Revision - (!reverse && document.Status == InventoryDocumentState.Reversed ? 2 : 1);
        if (boundId != operationId || inputRevision != revision)
            return "Conflicted";
        if (reverse)
        {
            var binding = connection.Query<OperationBinding>("""
                SELECT ReversalReason FROM dbo.InventoryOperation
                WHERE OperationId = @operationId AND DocumentId = @id AND ReversesOperationId = @PostedOperationId;
                """, new { id, operationId, document.PostedOperationId }).SingleOrDefault();
            if (binding is null || !string.Equals(binding.ReversalReason, reason?.Trim(), StringComparison.Ordinal))
                return "Conflicted";
        }
        return "Committed";
    }

    private InventoryDocumentDraft ValidateDraft(InventoryDocumentDraft draft)
    {
        var lines = draft?.Lines?.ToArray();
        if (draft is null || draft.DocumentDate == default || draft.DependsOnDocumentId is <= 0 ||
            draft.DocumentType is not ("GoodsReceive" or "SalesReturn" or "Issue" or NegativeStockPolicy.AdjustmentDocumentType
                or "Delivery" or "PurchaseReturn" or TransferDispatchType or PositiveAdjustmentType or ScrappingType) ||
            (draft.NegativeAdjustmentReason is not null && draft.DocumentType != NegativeStockPolicy.AdjustmentDocumentType) ||
            lines is not { Length: > 0 } || lines.Any(line => !IsDraftLineValid(draft.DocumentType, line)) ||
            lines.Select(line => line.LineId).Distinct().Count() != lines.Length)
            throw InvalidDocument();

        if ((IsStandaloneDraftType(draft.DocumentType) && draft.DependsOnDocumentId is not null) ||
            ((draft.DocumentType is TransferDispatchType or ScrappingType) && lines.Select(line => line.WarehouseId).Distinct().Count() != 1))
            throw InvalidDocument();

        return draft with { Lines = lines, NegativeAdjustmentReason = draft.NegativeAdjustmentReason is { } reason
            ? new NegativeStockPolicy(context).NormalizeReason(reason) : null };
    }

    private static bool IsStandaloneDraftType(string type) =>
        type is TransferDispatchType or PositiveAdjustmentType or ScrappingType or StockCountVarianceType;

    private static bool IsDraftLineValid(string type, InventoryDocumentLine? line) =>
        line is not null && line.LineId > 0 && line.WarehouseId > 0 && line.ProductId > 0 && line.UnitMeasureId > 0 &&
        line.Quantity is > 0 and <= MaxQuantityOrCost && decimal.Round(line.Quantity, 6) == line.Quantity &&
        (line.AcquisitionUnitCost is null || ((type is "GoodsReceive" or PositiveAdjustmentType) && line.AcquisitionUnitCost is decimal cost &&
            cost is >= 0 and <= MaxQuantityOrCost && decimal.Round(cost, 6) == cost)) &&
        (line.Reservation is null || (type == "Delivery" && line.Reservation.OrderId > 0 && line.Reservation.LineId > 0)) &&
        (line.OriginalLedgerId is null || (type is "SalesReturn" or "PurchaseReturn" && line.OriginalLedgerId > 0));

    private void ValidateAmountReceiptDraft(InventoryDocumentDraft draft)
    {
        if (draft.DocumentType != "GoodsReceive" || draft.DependsOnDocumentId is not null ||
            draft.Lines.Any(line => line.AcquisitionUnitCost is not null))
            throw InvalidDocument();
    }

    private void ValidateConfirmLines(DocumentHeader document, StoredLine[] lines)
    {
        var type = document.DocumentType;
        if (type == TransferReceiptType)
            throw InvalidDocument();
        if (document.UsesAcquisitionAmounts && lines.Any(line => line.AcquisitionUnitCost is not null))
            throw InvalidDocument();
        if ((type is "GoodsReceive" or PositiveAdjustmentType) && !document.UsesAcquisitionAmounts &&
            lines.Any(line => line.AcquisitionUnitCost is null))
            throw Error(nameof(InventoryValuationTexts.InventoryAcquisitionCostRequired), InventoryValuationTexts.InventoryAcquisitionCostRequired);
        if ((type == "Delivery" && lines.Any(line => line.ReservationOrderId is null || line.ReservationLineId is null)) ||
            (type is "SalesReturn" or "PurchaseReturn" && lines.Any(line => line.OriginalLedgerId is null)))
            throw InvalidDocument();
    }

    private void ValidateLineReferences(IDbConnection connection, IReadOnlyList<InventoryDocumentLine> lines)
    {
        foreach (var line in lines)
        {
            if (line.Reservation is { } reservation && !connection.Query<int>("""
                    SELECT 1 FROM dbo.InventoryReservation WHERE OrderId = @OrderId AND LineId = @LineId
                        AND WarehouseId = @WarehouseId AND ProductId = @ProductId;
                    """, new { reservation.OrderId, reservation.LineId, line.WarehouseId, line.ProductId }).Any())
                throw InvalidDocument();

            if (line.OriginalLedgerId is long ledgerId && !connection.Query<int>("""
                    SELECT 1 FROM dbo.InventoryLedger WHERE Id = @ledgerId AND WarehouseId = @WarehouseId AND ProductId = @ProductId;
                    """, new { ledgerId, line.WarehouseId, line.ProductId }).Any())
                throw InvalidDocument();
        }
    }

    private DocumentHeader LockAndAuthorize(IUnitOfWork unitOfWork, IDbConnection connection, long id, string permission,
        InventoryDocumentDraft? replacement = null)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        ValidateId(id);
        var hint = connection.Query<DependencyHint>("""
            SELECT DependsOnDocumentId FROM dbo.InventoryDocument WHERE Id = @id;
            """, new { id }).SingleOrDefault() ?? throw NotFound();
        var parents = new[] { hint.DependsOnDocumentId, replacement?.DependsOnDocumentId }.OfType<long>().Distinct().Order().ToArray();
        // Both dependency IDs precede the child. Lock the full intent before reading any warehouse membership.
        foreach (var parent in parents)
            LockDocument(connection, parent);
        LockDocument(connection, id);
        var document = ReadDocument(connection, id);
        if (document.DependsOnDocumentId != hint.DependsOnDocumentId)
            throw RevisionConflict();
        var warehouses = DocumentWarehouses(connection, id).Concat(parents.SelectMany(parent => DependencyWarehouses(connection, parent)));
        if (replacement is not null)
            warehouses = warehouses.Concat(replacement.Lines.Select(line => line.WarehouseId));
        Authorize(unitOfWork, permission, warehouses);
        return document;
    }

    private void LockDocument(IDbConnection connection, long id) =>
        InventoryLocks.Acquire(connection, LifecycleResource(id), context.Localizer);

    internal static string LifecycleResource(long id) => FormattableString.Invariant($"Inventory:Lifecycle:{id}");

    private void Authorize(IUnitOfWork unitOfWork, string permission, IEnumerable<int> warehouses) =>
        new WarehouseScope(context).RequireForWrite(unitOfWork, permission, warehouses.Distinct().Order().ToArray());

    private int[] DocumentWarehouses(IDbConnection connection, long id)
    {
        var warehouses = ReadWarehouses(connection, id);
        return warehouses.Length > 0 ? warehouses : throw NotFound();
    }

    private int[] DependencyWarehouses(IDbConnection connection, long? id)
    {
        if (id is not long dependencyId)
            return [];
        var warehouses = ReadWarehouses(connection, dependencyId);
        return warehouses.Length > 0 ? warehouses : throw InvalidDependency();
    }

    private static int[] ReadWarehouses(IDbConnection connection, long id) => connection.Query<int>("""
        SELECT DISTINCT WarehouseId FROM dbo.InventoryDocumentLine WHERE DocumentId = @id ORDER BY WarehouseId;
        """, new { id }).ToArray();

    private DocumentHeader ReadDocument(IDbConnection connection, long id) => connection.Query<DocumentHeader>("""
        SELECT Id, DocumentType, DocumentDate, State, Revision, DependsOnDocumentId, NegativeAdjustmentReason,
            ConfirmedCurrency, PostedOperationId, ReversalOperationId, UsesAcquisitionAmounts
        FROM dbo.InventoryDocument WHERE Id = @id;
        """, new { id }).SingleOrDefault() ?? throw NotFound();

    private static StoredLine[] ReadLines(IDbConnection connection, long id) => connection.Query<StoredLine>("""
        SELECT LineId, WarehouseId, ProductId, UnitMeasureId, Quantity, AcquisitionUnitCost, ReservationOrderId, ReservationLineId,
            OriginalLedgerId, SnapshotBaseUnitMeasureId, SnapshotFactor, SnapshotBaseQuantity
        FROM dbo.InventoryDocumentLine WHERE DocumentId = @id ORDER BY LineId;
        """, new { id }).ToArray();

    private static long InsertDocument(IDbConnection connection, string documentType, DateOnly documentDate,
        long? dependsOnDocumentId, string? negativeAdjustmentReason, bool usesAcquisitionAmounts) =>
        connection.Query<long>("""
            INSERT dbo.InventoryDocument (DocumentType, DocumentDate, State, Revision, DependsOnDocumentId,
                NegativeAdjustmentReason, UsesAcquisitionAmounts)
            VALUES (@documentType, @documentDate, 1, 1, @dependsOnDocumentId, @negativeAdjustmentReason, @usesAcquisitionAmounts);
            SELECT CONVERT(bigint, SCOPE_IDENTITY());
            """, new { documentType, documentDate = documentDate.ToDateTime(TimeOnly.MinValue), dependsOnDocumentId,
                negativeAdjustmentReason, usesAcquisitionAmounts }).Single();

    private static void InsertLines(IDbConnection connection, long id, IReadOnlyList<InventoryDocumentLine> lines)
    {
        foreach (var line in lines)
            connection.Execute("""
                INSERT dbo.InventoryDocumentLine (DocumentId, LineId, WarehouseId, ProductId, UnitMeasureId, Quantity,
                    AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId)
                VALUES (@id, @LineId, @WarehouseId, @ProductId, @UnitMeasureId, @Quantity,
                    @AcquisitionUnitCost, @ReservationOrderId, @ReservationLineId, @OriginalLedgerId);
                """, new { id, line.LineId, line.WarehouseId, line.ProductId, line.UnitMeasureId, line.Quantity,
                    line.AcquisitionUnitCost, ReservationOrderId = line.Reservation?.OrderId, ReservationLineId = line.Reservation?.LineId,
                    line.OriginalLedgerId });
    }

    private QuantityMovement FrozenMovement(string type, StoredLine line)
    {
        if (line.SnapshotBaseUnitMeasureId is not int baseUnit || line.SnapshotFactor is null ||
            line.SnapshotBaseQuantity is not decimal baseQuantity || baseUnit <= 0 || line.SnapshotFactor <= 0m || baseQuantity <= 0m)
            throw SnapshotMissing();
        var quantity = type is "GoodsReceive" or "SalesReturn" or TransferReceiptType or PositiveAdjustmentType ? baseQuantity : -baseQuantity;
        var reservation = line.ReservationOrderId is long orderId && line.ReservationLineId is long reservationLineId
            ? new ReservationUse(orderId, reservationLineId) : null;
        return new(line.LineId, line.WarehouseId, line.ProductId, baseUnit, quantity, reservation, line.AcquisitionUnitCost, line.OriginalLedgerId);
    }

    private void Advance(IDbConnection connection, DocumentHeader document, InventoryDocumentState state,
        string? confirmedCurrency = null, Guid? postedOperationId = null, Guid? reversalOperationId = null)
    {
        var updated = connection.Execute("""
            UPDATE dbo.InventoryDocument SET State = @nextState, Revision = Revision + 1,
                ConfirmedCurrency = COALESCE(@confirmedCurrency, ConfirmedCurrency),
                PostedOperationId = COALESCE(@postedOperationId, PostedOperationId),
                ReversalOperationId = COALESCE(@reversalOperationId, ReversalOperationId)
            WHERE Id = @Id AND Revision = @Revision AND State = @State;
            """, new { document.Id, document.Revision, document.State, nextState = (byte)state,
                confirmedCurrency, postedOperationId, reversalOperationId });
        if (updated != 1)
            throw RevisionConflict();
    }

    private void RequireTransition(DocumentHeader document, long revision, params InventoryDocumentState[] states)
    {
        if (document.Revision != revision || revision == long.MaxValue)
            throw RevisionConflict();
        if (!states.Contains(document.Status))
            throw Error(nameof(InventoryDocumentTexts.InventoryDocumentTransitionInvalid), InventoryDocumentTexts.InventoryDocumentTransitionInvalid);
    }

    private void ValidateCommandId(long id, Guid operationId)
    {
        ValidateId(id);
        if (operationId == Guid.Empty)
            throw InvalidDocument();
    }

    private void ValidateId(long id)
    {
        if (id <= 0)
            throw InvalidDocument();
    }

    private ValidationError InvalidDocument() => Error(nameof(InventoryDocumentTexts.InvalidInventoryDocument), InventoryDocumentTexts.InvalidInventoryDocument);
    private ValidationError NotFound() => Error(nameof(InventoryDocumentTexts.InventoryDocumentNotFound), InventoryDocumentTexts.InventoryDocumentNotFound);
    private ValidationError RevisionConflict() => Error(nameof(InventoryDocumentTexts.InventoryDocumentRevisionConflict), InventoryDocumentTexts.InventoryDocumentRevisionConflict);
    private ValidationError InvalidDependency() => Error(nameof(InventoryDocumentTexts.InventoryDocumentDependencyUnavailable), InventoryDocumentTexts.InventoryDocumentDependencyUnavailable);
    private ValidationError SnapshotMissing() => Error(nameof(InventoryDocumentTexts.InventoryDocumentSnapshotMissing), InventoryDocumentTexts.InventoryDocumentSnapshotMissing);
    private ValidationError ReplayConflict() => Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);
    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record DocumentHeader(long Id, string DocumentType, DateTime DocumentDate, byte State, long Revision,
        long? DependsOnDocumentId, string? NegativeAdjustmentReason, string? ConfirmedCurrency, Guid? PostedOperationId, Guid? ReversalOperationId,
        bool UsesAcquisitionAmounts)
    {
        public InventoryDocumentState Status => (InventoryDocumentState)State;
    }

    private sealed record OperationBinding(string? ReversalReason);
    private sealed record TransferAmount(long LineId, decimal Amount);

    private sealed record StoredLine(long LineId, int WarehouseId, int ProductId, int UnitMeasureId, decimal Quantity,
        decimal? AcquisitionUnitCost, long? ReservationOrderId, long? ReservationLineId, long? OriginalLedgerId,
        int? SnapshotBaseUnitMeasureId, decimal? SnapshotFactor, decimal? SnapshotBaseQuantity);

    private sealed record DependencyHint(long? DependsOnDocumentId);

    private sealed record ReturnSourceUnit(long LedgerId, int WarehouseId, int ProductId, int UnitMeasureId,
        int BaseUnitMeasureId, decimal Factor);
}

[NestedLocalTexts(Prefix = InventoryTexts.Prefix)]
internal static class InventoryDocumentTexts
{
    public static readonly LocalText InvalidInventoryDocument = "Provide a valid stock document and its lines.";
    public static readonly LocalText InventoryDocumentNotFound = "The stock document is unavailable.";
    public static readonly LocalText InventoryDocumentRevisionConflict = "The stock document changed. Reload it before retrying the command.";
    public static readonly LocalText InventoryDocumentTransitionInvalid = "This action is unavailable in the current stock document state.";
    public static readonly LocalText InventoryDocumentDependencyUnavailable = "The dependent stock document requires a valid posted source.";
    public static readonly LocalText InventoryDocumentSnapshotMissing = "The stock document lacks required confirmation or posting data.";
}
