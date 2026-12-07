import { fieldsProxy } from "@serenity-is/corelib";

export interface SalesDeliveryRow {
    DocumentId?: number;
    Id?: string;
    Number?: string;
    SalesOrderKey?: number;
    SalesOrderId?: string;
    SalesOrderNumber?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    DocumentDate?: string;
    State?: number;
    Revision?: string;
    ConfirmedCurrency?: string;
}

export abstract class SalesDeliveryRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'Sales.SalesDelivery';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<SalesDeliveryRow>();
}