import { fieldsProxy } from "@serenity-is/corelib";

export interface SalesOrderRow {
    Id?: string;
    Number?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    CustomerId?: number;
    CustomerName?: string;
    OrderDate?: string;
    State?: number;
    Revision?: string;
    TaxId?: number;
    ConfirmedCurrency?: string;
    TaxRate?: string;
    Subtotal?: string;
    TaxAmount?: string;
    Total?: string;
}

export abstract class SalesOrderRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'Sales.SalesOrder';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<SalesOrderRow>();
}