SET NOCOUNT ON;

IF OBJECT_ID('dbo.StockCount', 'U') IS NULL OR OBJECT_ID('dbo.StockCountLine', 'U') IS NULL
    OR OBJECT_ID('dbo.StockCountAudit', 'U') IS NULL OR OBJECT_ID('dbo.InventoryDocumentCountVariance', 'U') IS NULL
    THROW 51970, 'Missing stock count or inventory variance tables.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    JOIN dbo.StockCountLine AS line ON line.CountId = header.Id
    OUTER APPLY (
        SELECT COALESCE(SUM(ledger.QuantityDelta), 0) AS OnHand, COALESCE(MAX(ledger.Id), 0) AS LastLedger
        FROM dbo.InventoryLedger AS ledger
        WHERE ledger.WarehouseId = header.WarehouseId AND ledger.ProductId = line.ProductId
            AND ledger.Id <= line.SnapshotLedgerId
    ) AS snapshot
    OUTER APPLY (
        SELECT COALESCE(SUM(history.ValueDelta), 0) AS StockValue FROM (
            SELECT ledger.ValueDelta FROM dbo.InventoryLedger AS ledger
            WHERE ledger.WarehouseId = header.WarehouseId AND ledger.ProductId = line.ProductId
                AND ledger.Id <= line.SnapshotLedgerId
            UNION ALL
            SELECT settlement.ValueDelta FROM dbo.InventoryValueAdjustment AS settlement
            JOIN dbo.InventoryLedger AS receipt ON receipt.Id = settlement.ReceiptLedgerId
            WHERE receipt.WarehouseId = header.WarehouseId AND receipt.ProductId = line.ProductId
                AND receipt.Id <= line.SnapshotLedgerId
        ) AS history
    ) AS valuation
    WHERE (header.ConfirmedCurrency IS NULL AND (line.SnapshotBaseUnitMeasureId IS NOT NULL OR line.SnapshotLedgerId IS NOT NULL))
       OR (header.ConfirmedCurrency IS NOT NULL AND (
           line.SnapshotBaseUnitMeasureId IS NULL OR line.SnapshotFactor IS NULL OR line.SnapshotFactor <= 0
           OR line.SnapshotBaseQuantity IS NULL OR line.SnapshotBaseQuantity < 0 OR line.SnapshotOnHandQuantity IS NULL
           OR line.SnapshotOnHandQuantity < 0 OR line.SnapshotInventoryValue IS NULL
           OR COALESCE(line.SnapshotLedgerId, 0) <> snapshot.LastLedger OR line.SnapshotOnHandQuantity <> snapshot.OnHand
           OR line.SnapshotInventoryValue <> valuation.StockValue
           OR CONVERT(decimal(19,0), line.CountedQuantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
              <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000
           OR (line.SnapshotBaseQuantity > line.SnapshotOnHandQuantity AND line.SnapshotAcquisitionAmount IS NULL)
           OR (line.SnapshotBaseQuantity <= line.SnapshotOnHandQuantity AND line.SnapshotAcquisitionAmount IS NOT NULL)))
) THROW 51971, 'Stock count frozen quantity, warehouse watermark or valuation facts do not reconcile.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    LEFT JOIN dbo.InventoryDocument AS variance ON variance.Id = header.VarianceDocumentId
    LEFT JOIN dbo.StockCountAudit AS posting ON posting.CountId = header.Id AND posting.Action = 'Post'
    AND posting.Revision = header.Revision - CASE WHEN header.State = 5 THEN 1 ELSE 0 END
    WHERE header.State IN (3, 5) AND (
        posting.OperationId IS NULL OR posting.BusinessDate IS NULL
        OR (header.VarianceDocumentId IS NULL AND (header.State = 5 OR EXISTS (
            SELECT 1 FROM dbo.StockCountLine WHERE CountId = header.Id AND SnapshotBaseQuantity <> SnapshotOnHandQuantity)
            OR EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = posting.OperationId)))
        OR (header.VarianceDocumentId IS NOT NULL AND (
            variance.DocumentType <> 'StockCountVariance' OR variance.State <> header.State OR variance.PostedOperationId <> posting.OperationId
            OR EXISTS (
                SELECT 1 FROM dbo.StockCountLine AS line
                LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = variance.PostedOperationId AND ledger.LineId = line.LineId
                LEFT JOIN dbo.InventoryDocumentCountVariance AS payload ON payload.DocumentId = variance.Id AND payload.LineId = line.LineId
                WHERE line.CountId = header.Id AND (
                    (line.SnapshotBaseQuantity = line.SnapshotOnHandQuantity AND ledger.Id IS NOT NULL)
                    OR (line.SnapshotBaseQuantity <> line.SnapshotOnHandQuantity AND (
                        ledger.Id IS NULL OR ledger.ProductId <> line.ProductId OR ledger.WarehouseId <> header.WarehouseId
                        OR ledger.BaseUnitMeasureId <> line.SnapshotBaseUnitMeasureId
                        OR ledger.QuantityDelta <> line.SnapshotBaseQuantity - line.SnapshotOnHandQuantity OR ledger.ValueDelta IS NULL
                        OR payload.LineId IS NULL OR payload.QuantityDelta <> ledger.QuantityDelta
                        OR (ledger.QuantityDelta > 0 AND (ledger.ValueDelta <> line.SnapshotAcquisitionAmount
                            OR payload.AcquisitionAmount IS NULL OR payload.AcquisitionAmount <> line.SnapshotAcquisitionAmount))
                        OR (ledger.QuantityDelta < 0 AND (payload.AcquisitionAmount IS NOT NULL
                            OR (line.SnapshotBaseQuantity = 0 AND ledger.ValueDelta <> -line.SnapshotInventoryValue))))))
            OR EXISTS (SELECT 1 FROM dbo.InventoryLedger AS ledger LEFT JOIN dbo.StockCountLine AS line
                ON line.CountId = header.Id AND line.LineId = ledger.LineId
                WHERE ledger.OperationId = variance.PostedOperationId AND line.LineId IS NULL)))
    ))
) THROW 51972, 'Stock count movements and mandatory audit disagree with the signed physical variance.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    OUTER APPLY (SELECT COUNT_BIG(*) AS AuditCount FROM dbo.StockCountAudit WHERE CountId = header.Id) AS audits
    LEFT JOIN dbo.StockCountAudit AS latest ON latest.CountId = header.Id AND latest.Revision = header.Revision
    LEFT JOIN dbo.InventoryDocument AS variance ON variance.Id = header.VarianceDocumentId
    WHERE audits.AuditCount <> header.Revision OR latest.Revision IS NULL OR latest.ResultingState <> header.State
        OR (header.State = 5 AND (latest.Action <> 'Reverse' OR latest.OperationId IS NULL
            OR latest.OperationId <> variance.ReversalOperationId OR latest.BusinessDate IS NULL))
) THROW 51973, 'Stock count lifecycle audit has missing or conflicting revisions.', 1;

GO
-- Long multiplication with division at each decimal digit keeps all intermediates
-- below decimal(38,0), even when the unscaled product needs 47 digits. Each step
-- preserves quotient and remainder of the processed multiplier prefix exactly.
CREATE PROCEDURE #CountOracleRoundedRatio
    @Numerator decimal(28,0), @Multiplier decimal(19,0), @Divisor decimal(19,0),
    @Rounded decimal(28,0) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Digits varchar(19) = CONVERT(varchar(19), @Multiplier), @Position int = 1;
    DECLARE @Quotient decimal(38,0) = 0, @Remainder decimal(38,0) = 0;
    DECLARE @Whole decimal(38,0) = (@Numerator - @Numerator % @Divisor) / @Divisor;
    DECLARE @Fraction decimal(19,0) = @Numerator % @Divisor;
    WHILE @Position <= LEN(@Digits)
    BEGIN
        DECLARE @Digit int = CONVERT(int, SUBSTRING(@Digits, @Position, 1));
        DECLARE @Carry decimal(38,0) = @Remainder * 10 + @Fraction * @Digit;
        SET @Remainder = @Carry % @Divisor;
        SET @Quotient = @Quotient * 10 + @Whole * @Digit + (@Carry - @Remainder) / @Divisor;
        IF @Quotient >= 10000000000000000000000000000
            THROW 51974, 'Stock count valuation exceeds the authoritative micro-unit range.', 1;
        SET @Position += 1;
    END;
    IF @Remainder * 2 > @Divisor OR (@Remainder * 2 = @Divisor AND @Quotient % 2 = 1)
        SET @Quotient += 1;
    IF @Quotient >= 10000000000000000000000000000
        THROW 51974, 'Stock count rounded valuation exceeds the authoritative micro-unit range.', 1;
    SET @Rounded = @Quotient;
END;
GO

DECLARE @BookQuantity decimal(19,0), @BookValue decimal(28,0), @Variance decimal(19,0), @ExplicitCost decimal(19,0),
    @SnapshotAmount decimal(28,0), @LedgerAmount decimal(28,0), @LedgerCost decimal(19,0),
    @LedgerAcquisitionCost decimal(19,0), @ExpectedAmount decimal(28,0), @ExpectedCost decimal(28,0),
    @Basis decimal(28,0), @Divisor decimal(19,0), @Magnitude decimal(19,0), @MovementId bigint;

DECLARE CountValuation CURSOR LOCAL FAST_FORWARD FOR
    SELECT CONVERT(decimal(19,0), line.SnapshotOnHandQuantity * 1000000),
        CONVERT(decimal(28,0), line.SnapshotInventoryValue * 1000000),
        CONVERT(decimal(19,0), (line.SnapshotBaseQuantity - line.SnapshotOnHandQuantity) * 1000000),
        CONVERT(decimal(19,0), line.BaseUnitCost * 1000000),
        CONVERT(decimal(28,0), line.SnapshotAcquisitionAmount * 1000000),
        CONVERT(decimal(28,0), movement.ValueDelta * 1000000),
        CONVERT(decimal(19,0), movement.UnitCost * 1000000),
        CONVERT(decimal(19,0), movement.AcquisitionUnitCost * 1000000), movement.Id
    FROM dbo.StockCount AS header
    JOIN dbo.StockCountLine AS line ON line.CountId = header.Id
    LEFT JOIN dbo.InventoryDocument AS document ON document.Id = header.VarianceDocumentId
    LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
    WHERE line.SnapshotBaseQuantity <> line.SnapshotOnHandQuantity;

OPEN CountValuation;
WHILE 1 = 1
BEGIN
    FETCH NEXT FROM CountValuation INTO @BookQuantity, @BookValue, @Variance, @ExplicitCost, @SnapshotAmount,
        @LedgerAmount, @LedgerCost, @LedgerAcquisitionCost, @MovementId;
    IF @@FETCH_STATUS <> 0 BREAK;

    IF @BookQuantity = 0 AND @ExplicitCost IS NULL
        THROW 51974, 'A positive variance without book stock requires an explicit base-unit cost.', 1;

    SET @Basis = CASE WHEN @BookQuantity = 0 THEN @ExplicitCost ELSE @BookValue END;
    SET @Divisor = CASE WHEN @BookQuantity = 0 THEN 1000000 ELSE @BookQuantity END;
    SET @Magnitude = ABS(@Variance);
    IF @Variance = -@BookQuantity
        SET @ExpectedAmount = @BookValue;
    ELSE
        EXEC #CountOracleRoundedRatio @Basis, @Magnitude, @Divisor, @ExpectedAmount OUTPUT;

    IF @Variance > 0 AND (@SnapshotAmount IS NULL OR @SnapshotAmount <> @ExpectedAmount)
        THROW 51974, 'Frozen acquisition amount disagrees with independent rounded count valuation.', 1;
    IF @MovementId IS NULL CONTINUE;
    IF @LedgerAmount IS NULL OR @LedgerAmount <> SIGN(@Variance) * @ExpectedAmount
        THROW 51975, 'Posted signed amount disagrees with independent rounded count valuation.', 1;

    EXEC #CountOracleRoundedRatio @Basis, 1000000, @Divisor, @ExpectedCost OUTPUT;
    IF @LedgerCost IS NULL OR @LedgerCost <> @ExpectedCost
        OR (@Variance > 0 AND (@LedgerAcquisitionCost IS NULL OR @LedgerAcquisitionCost <> @ExpectedCost))
        OR (@Variance < 0 AND @LedgerAcquisitionCost IS NOT NULL)
        THROW 51976, 'Count movement unit cost disagrees with the independent descriptive cost.', 1;
END;
CLOSE CountValuation;
DEALLOCATE CountValuation;
DROP PROCEDURE #CountOracleRoundedRatio;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    JOIN dbo.InventoryDocument AS document ON document.Id = header.VarianceDocumentId
    WHERE header.State = 5 AND (
        EXISTS (SELECT line.Id, line.LineId, line.WarehouseId, line.ProductId, line.BaseUnitMeasureId,
                -line.QuantityDelta, -line.ValueDelta, line.UnitCost
            FROM dbo.InventoryLedger AS line WHERE line.OperationId = document.PostedOperationId
            EXCEPT
            SELECT OriginalLedgerId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta, ValueDelta, UnitCost
            FROM dbo.InventoryLedger WHERE OperationId = document.ReversalOperationId)
        OR (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WHERE OperationId = document.PostedOperationId)
            <> (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WHERE OperationId = document.ReversalOperationId)
    )
) THROW 51977, 'Count reversal does not compensate the exact signed original quantity and value.', 1;

PRINT '04C-ORACLE-01 PASS: frozen stock snapshots, signed stock count variance and durable audit reconcile';
PRINT '04R-F03 PASS: independent exact valuation, descriptive cost and signed reversal reconcile';
