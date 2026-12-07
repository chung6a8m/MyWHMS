export interface StockAdjustmentLineView {
    LineId?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    ProductId?: number;
    ProductName?: string;
    UnitMeasureId?: number;
    UnitName?: string;
    Quantity?: string;
    BaseUnitName?: string;
    BaseQuantity?: string;
    ConversionFactor?: string;
    BaseUnitCost?: string;
    PostedQuantity?: string;
    PostedValue?: string;
    SettlementValue?: string;
    ReversedQuantity?: string;
    ReversedValue?: string;
}