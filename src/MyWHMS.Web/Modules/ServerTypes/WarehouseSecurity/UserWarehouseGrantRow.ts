import { fieldsProxy } from "@serenity-is/corelib";

export interface UserWarehouseGrantRow {
    Id?: number;
    UserId?: number;
    WarehouseId?: number;
    AllWarehouses?: boolean;
    Username?: string;
    WarehouseName?: string;
}

export abstract class UserWarehouseGrantRow {
    static readonly idProperty = 'Id';
    static readonly localTextPrefix = 'WarehouseSecurity.UserWarehouseGrant';
    static readonly deletePermission = 'Warehouse:ManageScope';
    static readonly insertPermission = 'Warehouse:ManageScope';
    static readonly readPermission = 'Warehouse:ManageScope';
    static readonly updatePermission = 'Warehouse:ManageScope';

    static readonly Fields = fieldsProxy<UserWarehouseGrantRow>();
}