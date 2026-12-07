import { fieldsProxy } from "@serenity-is/corelib";

export interface StockCountRow {
    Id?: string;
    Number?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    DocumentDate?: string;
    State?: number;
    Revision?: string;
    ConfirmedCurrency?: string;
    HasVariance?: boolean;
}

export abstract class StockCountRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'StockCounts.StockCount';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<StockCountRow>();
}