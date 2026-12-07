import { fieldsProxy } from "@serenity-is/corelib";

export interface WarehouseTransferRow {
    Id?: string;
    Number?: string;
    SourceWarehouseId?: number;
    SourceWarehouseName?: string;
    DestinationWarehouseId?: number;
    DestinationWarehouseName?: string;
    DispatchDocumentId?: number;
    ReceiptDocumentId?: number;
    DocumentDate?: string;
    ReceiptDate?: string;
    State?: number;
    Revision?: string;
    ConfirmedCurrency?: string;
}

export abstract class WarehouseTransferRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'Transfers.WarehouseTransfer';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<WarehouseTransferRow>();
}