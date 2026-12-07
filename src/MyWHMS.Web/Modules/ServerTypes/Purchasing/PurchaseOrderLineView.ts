export interface PurchaseOrderLineView {
    LineId?: string;
    ProductId?: number;
    ProductName?: string;
    UnitMeasureId?: number;
    UnitName?: string;
    Quantity?: string;
    UnitPrice?: string;
    BaseUnitName?: string;
    BaseQuantity?: string;
    ConversionFactor?: string;
    LineAmount?: string;
    ReceivedQuantity?: string;
    ReceivedAmount?: string;
    UnfulfilledQuantity?: string;
    UnfulfilledAmount?: string;
}