-- The replacement source line is valid for the same order but points to a different product.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The purchase mutation probe requires an isolated fixture transaction.', 1;

DECLARE @WrongSourceDocument bigint, @WrongSourceLine bigint, @WrongSourceReplacement bigint;
SELECT TOP (1) @WrongSourceDocument = link.DocumentId, @WrongSourceLine = link.LineId,
    @WrongSourceReplacement = other.LineId
FROM dbo.PurchaseReceiptLine AS link
JOIN dbo.InventoryDocument AS document ON document.Id = link.DocumentId AND document.State = 3
JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = link.DocumentId AND line.LineId = link.LineId
JOIN dbo.Product AS product ON product.Id = line.ProductId
JOIN dbo.PurchaseOrderLine AS other ON other.PurchaseOrderId = link.PurchaseOrderId AND other.ProductId <> line.ProductId
WHERE product.Number = '03A-MULTI-A'
    AND NOT EXISTS (SELECT 1 FROM dbo.PurchaseReceiptLine AS currentLink WHERE currentLink.DocumentId = link.DocumentId
        AND currentLink.PurchaseOrderLineId = other.LineId)
ORDER BY link.DocumentId, link.LineId;
IF @WrongSourceDocument IS NULL
    THROW 51990, 'Missing expected purchase source link mutation target.', 1;

DISABLE TRIGGER dbo.TR_PurchaseReceiptLine_Frozen ON dbo.PurchaseReceiptLine;
UPDATE dbo.PurchaseReceiptLine SET PurchaseOrderLineId = @WrongSourceReplacement
WHERE DocumentId = @WrongSourceDocument AND LineId = @WrongSourceLine;
