import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface VendorCategoryRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class VendorCategoryRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.VendorCategory';
    static readonly lookupKey = 'MasterData.VendorCategory';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<VendorCategoryRow>('MasterData.VendorCategory') }
    static async getLookupAsync() { return getLookupAsync<VendorCategoryRow>('MasterData.VendorCategory') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<VendorCategoryRow>();
}