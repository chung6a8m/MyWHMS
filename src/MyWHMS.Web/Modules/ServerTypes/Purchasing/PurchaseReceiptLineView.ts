export interface PurchaseReceiptLineView {
    LineId?: string;
    PurchaseOrderLineId?: string;
    ProductName?: string;
    UnitMeasureId?: number;
    UnitName?: string;
    Quantity?: string;
    BaseUnitName?: string;
    BaseQuantity?: string;
    ConversionFactor?: string;
    AcquisitionAmount?: string;
    AcquisitionUnitCost?: string;
}