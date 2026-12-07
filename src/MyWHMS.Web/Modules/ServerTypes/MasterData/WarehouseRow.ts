import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface WarehouseRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class WarehouseRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.Warehouse';
    static readonly lookupKey = 'MasterData.Warehouse';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<WarehouseRow>('MasterData.Warehouse') }
    static async getLookupAsync() { return getLookupAsync<WarehouseRow>('MasterData.Warehouse') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<WarehouseRow>();
}