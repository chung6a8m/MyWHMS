IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The count valuation probe requires an isolated fixture transaction.', 1;

DECLARE @Probe varchar(40) = '$(ProbeCase)';
DECLARE @ProductNumber varchar(40) = CASE @Probe
    WHEN 'Snapshot' THEN '04C-04R-SNAPSHOT'
    WHEN 'Partial' THEN '04C-04R-PARTIAL'
    WHEN 'MissingCost' THEN '04C-04R-ZERO'
    WHEN 'OddTie' THEN '04C-04R-ROUND-ODD'
    WHEN 'EvenTie' THEN '04C-04R-ROUND-EVEN'
    WHEN 'Description' THEN '04C-MAX-COST'
    WHEN 'Reversal' THEN '04C-GAIN'
    ELSE '04C-04R-WIDE' END;

DECLARE @CountId bigint, @LineId bigint, @MovementId bigint, @WarehouseId int, @ProductId int, @DocumentId bigint;
SELECT @CountId = counted.Id, @LineId = line.LineId, @WarehouseId = counted.WarehouseId, @ProductId = product.Id,
    @DocumentId = document.Id, @MovementId = movement.Id
FROM dbo.StockCount AS counted
JOIN dbo.StockCountLine AS line ON line.CountId = counted.Id
JOIN dbo.Product AS product ON product.Id = line.ProductId AND product.Number = @ProductNumber
LEFT JOIN dbo.InventoryDocument AS document ON document.Id = counted.VarianceDocumentId
LEFT JOIN dbo.InventoryLedger AS movement ON movement.LineId = line.LineId AND movement.OperationId =
    CASE WHEN @Probe = 'Reversal' THEN document.ReversalOperationId ELSE document.PostedOperationId END;

IF @CountId IS NULL OR (@Probe <> 'Snapshot' AND @MovementId IS NULL)
    THROW 51990, 'Missing count valuation mutation fixture.', 1;

DISABLE TRIGGER ALL ON dbo.StockCountLine;
DISABLE TRIGGER ALL ON dbo.InventoryDocumentCountVariance;
DISABLE TRIGGER ALL ON dbo.InventoryLedger;
IF @Probe IN ('Snapshot', 'Coordinated', 'Projection', 'OddTie', 'EvenTie')
    UPDATE dbo.StockCountLine SET SnapshotAcquisitionAmount = SnapshotAcquisitionAmount + 0.000001
    WHERE CountId = @CountId AND LineId = @LineId;
IF @Probe IN ('Coordinated', 'Projection', 'OddTie', 'EvenTie')
    UPDATE dbo.InventoryDocumentCountVariance SET AcquisitionAmount = AcquisitionAmount + 0.000001
    WHERE DocumentId = @DocumentId AND LineId = @LineId;
IF @Probe IN ('Coordinated', 'Projection', 'OddTie', 'EvenTie', 'Partial', 'Reversal')
    UPDATE dbo.InventoryLedger SET ValueDelta = ValueDelta + 0.000001 WHERE Id = @MovementId;
IF @Probe = 'Projection'
BEGIN
    DISABLE TRIGGER ALL ON dbo.InventoryBalance;
    UPDATE dbo.InventoryBalance SET InventoryValue = InventoryValue + 0.000001
    WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
END;
IF @Probe = 'MissingCost'
BEGIN
    ALTER TABLE dbo.StockCountLine NOCHECK CONSTRAINT CK_StockCountLine_Snapshot;
    UPDATE dbo.StockCountLine SET BaseUnitCost = NULL WHERE CountId = @CountId AND LineId = @LineId;
END;
IF @Probe = 'Description'
    UPDATE dbo.InventoryLedger SET UnitCost = UnitCost - 0.000001 WHERE Id = @MovementId;
