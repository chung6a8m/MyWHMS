import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { StockAdjustmentRow } from "./StockAdjustmentRow";

export interface StockAdjustmentColumns {
    Number: Column<StockAdjustmentRow>;
    Kind: Column<StockAdjustmentRow>;
    ScrapWarehouseName: Column<StockAdjustmentRow>;
    DocumentDate: Column<StockAdjustmentRow>;
    State: Column<StockAdjustmentRow>;
}

export class StockAdjustmentColumns extends ColumnsBase<StockAdjustmentRow> {
    static readonly columnsKey = 'Adjustments.StockAdjustment';
    static readonly Fields = fieldsProxy<StockAdjustmentColumns>();
}