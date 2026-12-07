import { fieldsProxy } from "@serenity-is/corelib";

export interface PurchaseReceiptRow {
    DocumentId?: number;
    Id?: string;
    Number?: string;
    PurchaseOrderKey?: number;
    PurchaseOrderId?: string;
    PurchaseOrderNumber?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    DocumentDate?: string;
    State?: number;
    Revision?: string;
    ConfirmedCurrency?: string;
}

export abstract class PurchaseReceiptRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'Purchasing.PurchaseReceipt';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<PurchaseReceiptRow>();
}