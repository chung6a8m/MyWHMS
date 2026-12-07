import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface VendorRow {
    Id?: number;
    Number?: string;
    Name?: string;
    Description?: string;
    Street?: string;
    City?: string;
    State?: string;
    ZipCode?: string;
    Country?: string;
    PhoneNumber?: string;
    FaxNumber?: string;
    EmailAddress?: string;
    Website?: string;
    WhatsApp?: string;
    LinkedIn?: string;
    Facebook?: string;
    Instagram?: string;
    TwitterX?: string;
    TikTok?: string;
    VendorGroupId?: number;
    VendorCategoryId?: number;
    VendorGroupName?: string;
    VendorCategoryName?: string;
}

export abstract class VendorRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.Vendor';
    static readonly lookupKey = 'MasterData.Vendor';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<VendorRow>('MasterData.Vendor') }
    static async getLookupAsync() { return getLookupAsync<VendorRow>('MasterData.Vendor') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<VendorRow>();
}