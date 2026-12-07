import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { WarehouseRow } from "./WarehouseRow";

export interface WarehouseColumns {
    Id: Column<WarehouseRow>;
    Name: Column<WarehouseRow>;
    Description: Column<WarehouseRow>;
}

export class WarehouseColumns extends ColumnsBase<WarehouseRow> {
    static readonly columnsKey = 'MasterData.Warehouse';
    static readonly Fields = fieldsProxy<WarehouseColumns>();
}