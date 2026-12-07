-- Bind one delivery movement to a different valid reservation line of the same product.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The sales mutation probe requires an isolated fixture transaction.', 1;

DECLARE @WrongSalesMovement bigint, @WrongSalesLine bigint;
SELECT TOP (1) @WrongSalesMovement = movement.Id, @WrongSalesLine = other.LineId
FROM dbo.InventoryLedger AS movement
JOIN dbo.InventoryDocument AS document ON document.PostedOperationId = movement.OperationId AND document.State = 3
JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = document.Id
JOIN dbo.Product AS product ON product.Id = movement.ProductId
JOIN dbo.InventoryReservation AS other ON other.OrderId = movement.ReservationOrderId
    AND other.ProductId = movement.ProductId AND other.LineId <> movement.ReservationLineId
WHERE product.Number = '03B-VALUATION'
ORDER BY movement.Id, other.LineId;
IF @WrongSalesMovement IS NULL
    THROW 51990, 'Missing expected sales reservation-source mutation target.', 1;

DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryLedger SET ReservationLineId = @WrongSalesLine WHERE Id = @WrongSalesMovement;
