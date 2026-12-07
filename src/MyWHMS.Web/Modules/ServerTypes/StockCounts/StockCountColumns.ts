import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { StockCountRow } from "./StockCountRow";

export interface StockCountColumns {
    Number: Column<StockCountRow>;
    WarehouseName: Column<StockCountRow>;
    DocumentDate: Column<StockCountRow>;
    State: Column<StockCountRow>;
}

export class StockCountColumns extends ColumnsBase<StockCountRow> {
    static readonly columnsKey = 'StockCounts.StockCount';
    static readonly Fields = fieldsProxy<StockCountColumns>();
}