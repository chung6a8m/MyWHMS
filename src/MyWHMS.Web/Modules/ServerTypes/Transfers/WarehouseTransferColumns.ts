import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { WarehouseTransferRow } from "./WarehouseTransferRow";

export interface WarehouseTransferColumns {
    Number: Column<WarehouseTransferRow>;
    SourceWarehouseName: Column<WarehouseTransferRow>;
    DestinationWarehouseName: Column<WarehouseTransferRow>;
    DocumentDate: Column<WarehouseTransferRow>;
    State: Column<WarehouseTransferRow>;
}

export class WarehouseTransferColumns extends ColumnsBase<WarehouseTransferRow> {
    static readonly columnsKey = 'Transfers.WarehouseTransfer';
    static readonly Fields = fieldsProxy<WarehouseTransferColumns>();
}