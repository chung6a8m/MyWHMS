export interface SalesOrderLineView {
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
    DeliveredQuantity?: string;
    ReservedQuantity?: string;
    ReleasedQuantity?: string;
    UnfulfilledQuantity?: string;
}