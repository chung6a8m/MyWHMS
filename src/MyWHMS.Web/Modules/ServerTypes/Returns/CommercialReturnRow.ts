import { fieldsProxy } from "@serenity-is/corelib";

export interface CommercialReturnRow {
    Id?: string;
    DocumentId?: number;
    Number?: string;
    Kind?: string;
    SourceId?: string;
    SourceNumber?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    DocumentDate?: string;
    State?: number;
    Revision?: string;
    ConfirmedCurrency?: string;
}

export abstract class CommercialReturnRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Number';
    static readonly localTextPrefix = 'Returns.CommercialReturn';
    static readonly deletePermission = 'Warehouse:View';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<CommercialReturnRow>();
}