import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { PurchaseReceiptRow } from "./PurchaseReceiptRow";

export interface PurchaseReceiptColumns {
    Number: Column<PurchaseReceiptRow>;
    PurchaseOrderNumber: Column<PurchaseReceiptRow>;
    WarehouseName: Column<PurchaseReceiptRow>;
    DocumentDate: Column<PurchaseReceiptRow>;
    State: Column<PurchaseReceiptRow>;
}

export class PurchaseReceiptColumns extends ColumnsBase<PurchaseReceiptRow> {
    static readonly columnsKey = 'Purchasing.PurchaseReceipt';
    static readonly Fields = fieldsProxy<PurchaseReceiptColumns>();
}