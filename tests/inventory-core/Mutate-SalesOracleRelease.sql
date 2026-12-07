-- Shift one released unit back to RemainingQuantity without changing total consumed quantity.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The sales mutation probe requires an isolated fixture transaction.', 1;

DECLARE @WrongReleaseOrder bigint, @WrongReleaseLine bigint;
SELECT TOP (1) @WrongReleaseOrder = reservation.OrderId, @WrongReleaseLine = reservation.LineId
FROM dbo.SalesOrder AS sales
JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = sales.ReservationOrderId
JOIN dbo.Product AS product ON product.Id = reservation.ProductId
WHERE sales.State = 3 AND reservation.ReleasedQuantity >= 1 AND product.Number = '03B-CLOSE'
ORDER BY reservation.LineId;
IF @WrongReleaseOrder IS NULL
    THROW 51990, 'Missing expected sales release mutation target.', 1;

-- This oracle probe intentionally bypasses only the terminal quantity guard.
IF OBJECT_ID('dbo.TR_InventoryReservation_SalesRelease', 'TR') IS NOT NULL
    DISABLE TRIGGER dbo.TR_InventoryReservation_SalesRelease ON dbo.InventoryReservation;
UPDATE dbo.InventoryReservation SET ReleasedQuantity = ReleasedQuantity - 1, RemainingQuantity = RemainingQuantity + 1
WHERE OrderId = @WrongReleaseOrder AND LineId = @WrongReleaseLine;
IF OBJECT_ID('dbo.TR_InventoryReservation_SalesRelease', 'TR') IS NOT NULL
    ENABLE TRIGGER dbo.TR_InventoryReservation_SalesRelease ON dbo.InventoryReservation;
