import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface VendorGroupRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class VendorGroupRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.VendorGroup';
    static readonly lookupKey = 'MasterData.VendorGroup';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<VendorGroupRow>('MasterData.VendorGroup') }
    static async getLookupAsync() { return getLookupAsync<VendorGroupRow>('MasterData.VendorGroup') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<VendorGroupRow>();
}