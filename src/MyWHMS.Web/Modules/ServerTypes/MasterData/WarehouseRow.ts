import { fieldsProxy } from "@serenity-is/corelib";

export interface WarehouseRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class WarehouseRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.Warehouse';
    static readonly deletePermission = 'Warehouse:Delete';
    static readonly insertPermission = 'Warehouse:Create';
    static readonly readPermission = 'Warehouse:View';
    static readonly updatePermission = 'Warehouse:Update';

    static readonly Fields = fieldsProxy<WarehouseRow>();
}