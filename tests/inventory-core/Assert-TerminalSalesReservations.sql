SET NOCOUNT ON;

IF DB_NAME() NOT IN ('InventoryFresh', 'InventoryUpgrade') OR @@TRANCOUNT <> 0
    THROW 51990, 'The terminal guard probe requires an isolated fixture database.', 1;

IF EXISTS (
    SELECT 1 FROM sys.triggers
    WHERE parent_id IN (OBJECT_ID('dbo.InventoryReservation'), OBJECT_ID('dbo.InventoryReservationOrder'))
        AND is_disabled = 1
)
    THROW 51990, 'All reservation triggers must be enabled for guard checks.', 1;

DECLARE @targets TABLE (State tinyint PRIMARY KEY, OrderId bigint NOT NULL);
INSERT @targets
SELECT sales.State, allocation.OrderId
FROM dbo.SalesOrder AS sales
JOIN dbo.InventoryReservation AS allocation ON allocation.OrderId = sales.ReservationOrderId
JOIN dbo.Product AS product ON product.Id = allocation.ProductId
WHERE (sales.State = 3 AND product.Number = '03B-CLOSE' OR sales.State = 4 AND product.Number = '03B-CANCEL')
    AND allocation.LineId = 1 AND allocation.ReleasedQuantity = 2 AND allocation.RemainingQuantity = 0;
IF (SELECT COUNT(*) FROM @targets) <> 2
    THROW 51990, 'Expected two partially fulfilled terminal sales reservations.', 1;

DECLARE @case int = 1, @error int, @affected int, @observedFailures int = 0;
WHILE @case <= 5
BEGIN
    SET @error = NULL;
    SET @affected = NULL;
    BEGIN TRY
        BEGIN TRANSACTION;
        IF @case IN (1, 2, 5)
        BEGIN
            UPDATE allocation SET ReleasedQuantity = ReleasedQuantity - 1, RemainingQuantity = RemainingQuantity + 1
            FROM dbo.InventoryReservation AS allocation JOIN @targets AS target ON target.OrderId = allocation.OrderId
            WHERE allocation.LineId = 1 AND (target.State = @case + 2 OR @case = 5);
            SET @affected = @@ROWCOUNT;
        END
        ELSE
        BEGIN
            UPDATE reservation SET ReleaseAction = CASE WHEN @case = 3 THEN NULL ELSE 1 END
            FROM dbo.InventoryReservationOrder AS reservation JOIN @targets AS target ON target.OrderId = reservation.OrderId
            WHERE target.State = 3;
            SET @affected = @@ROWCOUNT;
        END;
        ROLLBACK TRANSACTION;
    END TRY
    BEGIN CATCH
        SET @error = ERROR_NUMBER();
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    END CATCH;
    IF @error = 51118
        SELECT CONCAT('PASS SQL terminal guard case ', @case, '; error ', @error) AS Receipt;
    ELSE IF @error IS NULL AND @affected = IIF(@case = 5, 2, 1)
    BEGIN
        SET @observedFailures += 1;
        SELECT CONCAT('RED SQL terminal guard case ', @case, '; mutation accepted for ', @affected, ' row(s)') AS Receipt;
    END
    ELSE
        THROW 51990, 'Unexpected terminal guard outcome.', 1;
    SET @case += 1;
END;

IF EXISTS (
    SELECT 1 FROM @targets AS target
    JOIN dbo.InventoryReservation AS allocation ON allocation.OrderId = target.OrderId
    JOIN dbo.InventoryReservationOrder AS reservation ON reservation.OrderId = target.OrderId
    WHERE allocation.LineId = 1 AND (allocation.RemainingQuantity <> 0 OR allocation.ReleasedQuantity <> 2
        OR ISNULL(reservation.ReleaseAction, 0) <> CASE WHEN target.State = 3 THEN 2 ELSE 1 END)
)
    THROW 51990, 'The terminal guard probe changed persisted fixture state.', 1;
IF @observedFailures > 0
    THROW 51929, 'Terminal reservation mutation was accepted with triggers enabled.', 1;
