export interface StockAdjustmentLineRequest {
    WarehouseId?: number;
    ProductId?: number;
    UnitMeasureId?: number;
    Quantity?: string;
    BaseUnitCost?: string;
}