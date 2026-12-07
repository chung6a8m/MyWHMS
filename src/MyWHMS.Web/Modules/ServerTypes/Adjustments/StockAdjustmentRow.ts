import { fieldsProxy } from "@serenity-is/corelib";

export interface StockAdjustmentRow {
    Id?: string;
    DocumentId?: number;
    Number?: string;
    Kind?: number;
    Reason?: string;
    ScrapWarehouseId?: number;
    ScrapWarehouseName?: string;
    DocumentDate?: string;
    State?: number;
    Revision?: string;
    ConfirmedCurrency?: string;
}

export abstract class StockAdjustmentRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'Adjustments.StockAdjustment';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<StockAdjustmentRow>();
}