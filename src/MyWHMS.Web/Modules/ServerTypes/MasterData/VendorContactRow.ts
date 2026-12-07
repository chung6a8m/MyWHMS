import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface VendorContactRow {
    Id?: number;
    Number?: string;
    Name?: string;
    Description?: string;
    JobTitle?: string;
    PhoneNumber?: string;
    EmailAddress?: string;
    VendorId?: number;
    VendorNumber?: string;
}

export abstract class VendorContactRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.VendorContact';
    static readonly lookupKey = 'MasterData.VendorContact';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<VendorContactRow>('MasterData.VendorContact') }
    static async getLookupAsync() { return getLookupAsync<VendorContactRow>('MasterData.VendorContact') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<VendorContactRow>();
}