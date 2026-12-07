import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { PurchaseOrderRow } from "./PurchaseOrderRow";

export interface PurchaseOrderColumns {
    Number: Column<PurchaseOrderRow>;
    WarehouseName: Column<PurchaseOrderRow>;
    VendorName: Column<PurchaseOrderRow>;
    OrderDate: Column<PurchaseOrderRow>;
    State: Column<PurchaseOrderRow>;
}

export class PurchaseOrderColumns extends ColumnsBase<PurchaseOrderRow> {
    static readonly columnsKey = 'Purchasing.PurchaseOrder';
    static readonly Fields = fieldsProxy<PurchaseOrderColumns>();
}