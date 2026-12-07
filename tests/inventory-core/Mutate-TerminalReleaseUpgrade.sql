-- Only the disposable 1100 upgrade fixture may stage or undo this drift.
SET NOCOUNT ON;
IF DB_NAME() NOT IN ('InventoryFresh', 'InventoryUpgrade') OR @@TRANCOUNT <> 0
    OR (SELECT MAX(Version) FROM dbo.VersionInfo) <> 20261207110000
    OR $(ReleaseDelta) NOT IN (-1, 1)
    THROW 51990, 'The release upgrade probe requires an isolated 1100 fixture.', 1;

DECLARE @delta decimal(19,6) = $(ReleaseDelta);
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE allocation SET ReleasedQuantity = ReleasedQuantity + @delta
FROM dbo.InventoryReservation AS allocation
JOIN dbo.SalesOrder AS sales ON sales.ReservationOrderId = allocation.OrderId
JOIN dbo.InventoryReservationOrder AS reservation ON reservation.OrderId = allocation.OrderId
JOIN dbo.Product AS product ON product.Id = allocation.ProductId
WHERE (sales.State = 3 AND product.Number = '03B-CLOSE' OR sales.State = 4 AND product.Number = '03B-CANCEL')
    AND reservation.ReleaseAction = CASE WHEN sales.State = 3 THEN 2 ELSE 1 END
    AND allocation.LineId = 1 AND allocation.RemainingQuantity = 0
    AND allocation.ReleasedQuantity = CASE WHEN @delta = -1 THEN 2 ELSE 1 END;
IF @@ROWCOUNT <> 2
    THROW 51990, 'Expected two terminal allocations with an intact marker and zero remaining quantity.', 1;
COMMIT TRANSACTION;
SELECT CONCAT('Terminal release-only fixture delta applied to two reservations: ', @delta) AS Receipt;
