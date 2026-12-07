import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface CustomerContactRow {
    Id?: number;
    Number?: string;
    Name?: string;
    Description?: string;
    JobTitle?: string;
    PhoneNumber?: string;
    EmailAddress?: string;
    CustomerId?: number;
    CustomerNumber?: string;
}

export abstract class CustomerContactRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.CustomerContact';
    static readonly lookupKey = 'MasterData.CustomerContact';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<CustomerContactRow>('MasterData.CustomerContact') }
    static async getLookupAsync() { return getLookupAsync<CustomerContactRow>('MasterData.CustomerContact') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<CustomerContactRow>();
}