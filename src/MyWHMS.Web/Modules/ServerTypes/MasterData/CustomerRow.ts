import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface CustomerRow {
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
    CustomerGroupId?: number;
    CustomerCategoryId?: number;
    CustomerGroupName?: string;
    CustomerCategoryName?: string;
}

export abstract class CustomerRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.Customer';
    static readonly lookupKey = 'MasterData.Customer';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<CustomerRow>('MasterData.Customer') }
    static async getLookupAsync() { return getLookupAsync<CustomerRow>('MasterData.Customer') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<CustomerRow>();
}