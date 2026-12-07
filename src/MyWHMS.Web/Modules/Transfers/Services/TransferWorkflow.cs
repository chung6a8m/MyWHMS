using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Transfers;

public enum TransferState : byte
{
    Draft = 1,
    Confirmed = 2,
    Dispatched = 3,
    Received = 4,
    Cancelled = 5,
    Reversed = 6
}

public enum TransferAction : byte
{
    Confirm = 1,
    Cancel = 2,
    Dispatch = 3,
    Receive = 4,
    ReverseReceipt = 5,
    ReverseDispatch = 6
}

public sealed record TransferDraftLine(int ProductId, int UnitMeasureId, decimal Quantity);

public sealed record TransferResult(long Id, long Revision, TransferState State, Guid? OperationId = null, bool Replayed = false);

/// <summary>Runs both sides of a warehouse transfer against the caller's active transaction.</summary>
public sealed class TransferWorkflow(IRequestContext context, TimeProvider? clock = null)
{
    private const decimal MaxQuantity = 9999999999999.999999m;
    private readonly InventoryDocuments documents = new(context, clock);
    private readonly WarehouseScope scope = new(context);

    public TransferResult Save(IUnitOfWork uow, long? id, long? revision, int sourceWarehouseId, int destinationWarehouseId,
        DateOnly documentDate, IReadOnlyList<TransferDraftLine> lines)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var copy = lines?.ToArray();
        if (id.HasValue != revision.HasValue || sourceWarehouseId <= 0 || destinationWarehouseId <= 0 ||
            sourceWarehouseId == destinationWarehouseId || documentDate == default || copy is not { Length: > 0 } ||
            copy.Any(line => line is null || line.ProductId <= 0 || line.UnitMeasureId <= 0 ||
                line.Quantity is <= 0 or > MaxQuantity || decimal.Round(line.Quantity, 6) != line.Quantity))
            throw InvalidTransfer();

        var warehouses = new[] { sourceWarehouseId, destinationWarehouseId };
        var stored = id is long existingId ? LockTransfer(uow, connection, existingId, permission, warehouses) : null;
        if (stored is null)
            scope.RequireForWrite(uow, permission, warehouses);
        else
        {
            RequireRevision(stored, revision.GetValueOrDefault());
            if (stored.Status != TransferState.Draft)
                throw TransitionInvalid();
        }

        foreach (var productId in copy.Select(line => line.ProductId).Distinct())
            if (!connection.Query<int>("SELECT 1 FROM dbo.Product WHERE Id = @productId;", new { productId }).Any())
                throw InvalidTransfer();
        foreach (var unitId in copy.Select(line => line.UnitMeasureId).Distinct())
            if (!connection.Query<int>("SELECT 1 FROM dbo.UnitMeasure WHERE Id = @unitId;", new { unitId }).Any())
                throw InvalidTransfer();

        var draft = new InventoryDocumentDraft(InventoryDocuments.TransferDispatchType, documentDate, copy.Select((line, index) =>
            new InventoryDocumentLine(index + 1L, sourceWarehouseId, line.ProductId, line.UnitMeasureId, line.Quantity)).ToArray());
        TransferResult saved = null!;
        InventoryWrites.Atomic(connection, "WarehouseTransferSave", () =>
        {
            if (stored is null)
            {
                var number = DocumentNumberAllocator.Next(uow, "WarehouseTransfer", context.Localizer);
                var dispatch = documents.Create(uow, draft);
                var transferId = connection.Query<long>("""
                    INSERT dbo.WarehouseTransfer (Number, SourceWarehouseId, DestinationWarehouseId, DispatchDocumentId, State, Revision)
                    VALUES (@number, @sourceWarehouseId, @destinationWarehouseId, @DispatchDocumentId, 1, 1);
                    SELECT CONVERT(bigint, SCOPE_IDENTITY());
                    """, new { number, sourceWarehouseId, destinationWarehouseId, DispatchDocumentId = dispatch.Id }).Single();
                saved = new(transferId, 1, TransferState.Draft);
                return;
            }

            documents.Update(uow, stored.DispatchDocumentId, stored.DispatchRevision, draft);
            var updated = connection.Execute("""
                UPDATE dbo.WarehouseTransfer
                SET SourceWarehouseId = @sourceWarehouseId, DestinationWarehouseId = @destinationWarehouseId, Revision = Revision + 1
                WHERE Id = @Id AND Revision = @Revision;
                """, new { stored.Id, stored.Revision, sourceWarehouseId, destinationWarehouseId });
            if (updated != 1)
                throw RevisionConflict();
            saved = new(stored.Id, stored.Revision + 1, TransferState.Draft);
        });
        return saved;
    }

    public TransferResult Change(IUnitOfWork uow, long id, long revision, TransferAction action, Guid? operationId = null,
        string? reason = null, DateOnly? receiptDate = null)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var transfer = LockTransfer(uow, connection, id, Permission(action));
        var command = ValidateCommand(action, operationId, reason, receiptDate);
        if (operationId is Guid operation)
        {
            var bound = ReadBinding(connection, id, revision, operation);
            if (bound is not null)
            {
                if (bound.OperationId == operation && bound.InputRevision != revision)
                    throw RevisionConflict();
                if (!bound.Matches(revision, command))
                    throw ReplayConflict();
                return new(id, bound.ResultingRevision, (TransferState)bound.ResultingState, operation, Replayed: true);
            }
        }

        RequireRevision(transfer, revision);
        if (!IsAvailable(transfer.Status, action))
        {
            if (action == TransferAction.ReverseDispatch && transfer.Status == TransferState.Received)
                throw Error(nameof(InventoryReversalTexts.InventoryReversalHasDependents), InventoryReversalTexts.InventoryReversalHasDependents);
            throw TransitionInvalid();
        }

        if (operationId is Guid newOperation)
        {
            // The stock engine uses the same operation lock. Take it before resolving the receipt date and acquiring stock locks.
            InventoryLocks.Acquire(connection, $"Inventory:Operation:{newOperation:D}", context.Localizer);
            if (KnownOperation(connection, newOperation))
                throw ReplayConflict();
        }

        var nextState = ResultingState(action);
        var nextRevision = transfer.Revision + 1;
        InventoryWrites.Atomic(connection, "WarehouseTransferChange", () =>
        {
            var affected = Execute(uow, connection, transfer, command);
            if (operationId is Guid stockOperation)
                connection.Execute("""
                    INSERT dbo.WarehouseTransferCommand (OperationId, TransferId, Action, InputRevision,
                        ResultingState, ResultingRevision, InventoryDocumentId, ReversalReason, ReceiptDate)
                    VALUES (@stockOperation, @id, @action, @revision, @NextState, @nextRevision, @InventoryDocumentId,
                        @Reason, @ReceiptDate);
                    """, new { stockOperation, id, action = (byte)action, revision, NextState = (byte)nextState, nextRevision,
                        InventoryDocumentId = affected.Id, command.Reason, command.ReceiptDate });

            var updated = connection.Execute("""
                UPDATE dbo.WarehouseTransfer SET State = @NextState, Revision = @nextRevision, ReceiptDocumentId = @ReceiptDocumentId
                WHERE Id = @id AND Revision = @revision;
                """, new { id, revision, NextState = (byte)nextState, nextRevision,
                    ReceiptDocumentId = action == TransferAction.Receive ? (long?)affected.Id : null });
            if (updated != 1)
                throw RevisionConflict();
        });
        return new(id, nextRevision, nextState, operationId);
    }

    public string Inspect(IUnitOfWork uow, long id, long revision, TransferAction action, Guid operationId, string? reason = null,
        DateOnly? receiptDate = null)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var transfer = LockTransfer(uow, connection, id, Permission(action), shared: true);
        var command = ValidateCommand(action, operationId, reason, receiptDate);
        var bound = ReadBinding(connection, id, revision, operationId);
        if (bound is not null)
            return bound.Matches(revision, command) ? "Committed" : "Conflicted";

        return transfer.Revision == revision && revision < long.MaxValue && IsAvailable(transfer.Status, action)
            ? "Unknown" : "Conflicted";
    }

    internal void LockAuthorized(IUnitOfWork uow, long id, string permission) =>
        _ = LockTransfer(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, permission, shared: true);

    private StoredTransfer LockTransfer(IUnitOfWork uow, IDbConnection connection, long id, string permission,
        int[]? replacementWarehouses = null, bool shared = false)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (id <= 0)
            throw InvalidTransfer();
        InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:WarehouseTransfer:{id}"), context.Localizer, shared);
        var transfer = connection.Query<StoredTransfer>("""
            SELECT transfer.Id, transfer.State, transfer.Revision, transfer.SourceWarehouseId, transfer.DestinationWarehouseId,
                transfer.DispatchDocumentId, dispatch.Revision AS DispatchRevision, transfer.ReceiptDocumentId,
                receipt.Revision AS ReceiptRevision
            FROM dbo.WarehouseTransfer AS transfer
            JOIN dbo.InventoryDocument AS dispatch ON dispatch.Id = transfer.DispatchDocumentId
            LEFT JOIN dbo.InventoryDocument AS receipt ON receipt.Id = transfer.ReceiptDocumentId
            WHERE transfer.Id = @id;
            """, new { id }).SingleOrDefault() ?? throw Error(nameof(TransferValidationTexts.TransferNotFound), TransferValidationTexts.TransferNotFound);

        // The transfer lock comes first, then the parent and any effective receipt, then the grants and stock keys.
        if (!shared)
        {
            InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(transfer.DispatchDocumentId), context.Localizer);
            if (transfer.ReceiptDocumentId is long receiptId)
                InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(receiptId), context.Localizer);
        }
        int[] warehouses = [transfer.SourceWarehouseId, transfer.DestinationWarehouseId, ..replacementWarehouses ?? []];
        scope.RequireForWrite(uow, permission, warehouses);
        return transfer;
    }

    private InventoryDocumentResult Execute(IUnitOfWork uow, IDbConnection connection, StoredTransfer transfer, Command command)
    {
        var dispatchId = transfer.DispatchDocumentId;
        var dispatchRevision = transfer.DispatchRevision;
        var operationId = command.OperationId.GetValueOrDefault();
        switch (command.Action)
        {
            case TransferAction.Confirm:
                return documents.Confirm(uow, dispatchId, dispatchRevision);
            case TransferAction.Cancel:
                return documents.Cancel(uow, dispatchId, dispatchRevision);
            case TransferAction.Dispatch:
                return documents.Post(uow, dispatchId, dispatchRevision, operationId);
            case TransferAction.Receive:
                var date = command.ReceiptDate ?? InventoryMasterData.GetPostingTime(
                    InventoryMasterData.LockCompany(connection).BusinessTimeZone, clock).BusinessDate;
                var receipt = documents.CreateTransferReceipt(uow, dispatchId, transfer.DestinationWarehouseId, DateOnly.FromDateTime(date));
                return documents.PostTransferReceipt(uow, receipt.Id, receipt.Revision, operationId);
            case TransferAction.ReverseReceipt:
                return documents.Reverse(uow, transfer.ReceiptDocumentId.GetValueOrDefault(), transfer.ReceiptRevision.GetValueOrDefault(),
                    operationId, command.Reason!);
            case TransferAction.ReverseDispatch:
                return documents.Reverse(uow, dispatchId, dispatchRevision, operationId, command.Reason!);
            default:
                throw InvalidTransfer();
        }
    }

    private static StoredBinding? ReadBinding(IDbConnection connection, long id, long revision, Guid operationId) =>
        connection.Query<StoredBinding>("""
            SELECT TOP (1) OperationId, Action, InputRevision, ResultingState, ResultingRevision, ReversalReason, ReceiptDate
            FROM dbo.WarehouseTransferCommand
            WHERE TransferId = @id AND (OperationId = @operationId OR InputRevision = @revision)
            ORDER BY CASE WHEN OperationId = @operationId THEN 0 ELSE 1 END;
            """, new { id, revision, operationId }).SingleOrDefault();

    private static bool KnownOperation(IDbConnection connection, Guid operationId) => connection.Query<int>("""
        SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @operationId;
        """, new { operationId }).Any();

    private Command ValidateCommand(TransferAction action, Guid? operationId, string? reason, DateOnly? receiptDate)
    {
        var stockAction = action is TransferAction.Dispatch or TransferAction.Receive or TransferAction.ReverseReceipt or TransferAction.ReverseDispatch;
        if (stockAction != operationId.HasValue || operationId == Guid.Empty ||
            (receiptDate.HasValue && (action != TransferAction.Receive || receiptDate == DateOnly.MinValue)))
            throw InvalidTransfer();

        if (action is TransferAction.ReverseReceipt or TransferAction.ReverseDispatch)
        {
            reason = reason?.Trim();
            if (reason is not { Length: > 0 and <= 250 } || reason.Any(char.IsControl))
                throw Error(nameof(InventoryReversalTexts.InventoryReversalConflict), InventoryReversalTexts.InventoryReversalConflict);
        }
        else if (reason is not null)
            throw InvalidTransfer();
        return new(action, operationId, reason, receiptDate?.ToDateTime(TimeOnly.MinValue));
    }

    private static bool IsAvailable(TransferState state, TransferAction action) => (state, action) switch
    {
        (TransferState.Draft, TransferAction.Confirm or TransferAction.Cancel) => true,
        (TransferState.Confirmed, TransferAction.Dispatch or TransferAction.Cancel) => true,
        (TransferState.Dispatched, TransferAction.Receive or TransferAction.ReverseDispatch) => true,
        (TransferState.Received, TransferAction.ReverseReceipt) => true,
        _ => false
    };

    private TransferState ResultingState(TransferAction action) => action switch
    {
        TransferAction.Confirm => TransferState.Confirmed,
        TransferAction.Cancel => TransferState.Cancelled,
        TransferAction.Dispatch or TransferAction.ReverseReceipt => TransferState.Dispatched,
        TransferAction.Receive => TransferState.Received,
        TransferAction.ReverseDispatch => TransferState.Reversed,
        _ => throw InvalidTransfer()
    };

    private string Permission(TransferAction action) => action switch
    {
        TransferAction.Confirm => WarehousePermissionKeys.Confirm,
        TransferAction.Cancel => WarehousePermissionKeys.Cancel,
        TransferAction.Dispatch or TransferAction.Receive => WarehousePermissionKeys.Post,
        TransferAction.ReverseReceipt or TransferAction.ReverseDispatch => WarehousePermissionKeys.Reverse,
        _ => throw InvalidTransfer()
    };

    private void RequireRevision(StoredTransfer transfer, long revision)
    {
        if (transfer.Revision != revision || revision == long.MaxValue)
            throw RevisionConflict();
    }

    private ValidationError InvalidTransfer() => Error(nameof(TransferValidationTexts.InvalidTransfer), TransferValidationTexts.InvalidTransfer);
    private ValidationError RevisionConflict() => Error(nameof(InventoryDocumentTexts.InventoryDocumentRevisionConflict),
        InventoryDocumentTexts.InventoryDocumentRevisionConflict);
    private ValidationError TransitionInvalid() => Error(nameof(InventoryDocumentTexts.InventoryDocumentTransitionInvalid),
        InventoryDocumentTexts.InventoryDocumentTransitionInvalid);
    private ValidationError ReplayConflict() => Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);
    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredTransfer(long Id, byte State, long Revision, int SourceWarehouseId, int DestinationWarehouseId,
        long DispatchDocumentId, long DispatchRevision, long? ReceiptDocumentId, long? ReceiptRevision)
    {
        public TransferState Status => (TransferState)State;
    }

    private sealed record Command(TransferAction Action, Guid? OperationId, string? Reason, DateTime? ReceiptDate);

    private sealed record StoredBinding(Guid OperationId, byte Action, long InputRevision, byte ResultingState, long ResultingRevision,
        string? ReversalReason, DateTime? ReceiptDate)
    {
        public bool Matches(long revision, Command command) => OperationId == command.OperationId && InputRevision == revision &&
            Action == (byte)command.Action && string.Equals(ReversalReason, command.Reason, StringComparison.Ordinal) &&
            ReceiptDate == command.ReceiptDate;
    }
}

[NestedLocalTexts(Prefix = "WHMS.Transfers.Validation.")]
internal static class TransferValidationTexts
{
    public static readonly LocalText InvalidTransfer = "Provide a valid transfer with two distinct warehouses and valid lines or command details.";
    public static readonly LocalText TransferNotFound = "The warehouse transfer is unavailable.";
}
