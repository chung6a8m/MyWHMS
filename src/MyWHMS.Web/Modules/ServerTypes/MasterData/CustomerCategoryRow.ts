import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface CustomerCategoryRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class CustomerCategoryRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.CustomerCategory';
    static readonly lookupKey = 'MasterData.CustomerCategory';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<CustomerCategoryRow>('MasterData.CustomerCategory') }
    static async getLookupAsync() { return getLookupAsync<CustomerCategoryRow>('MasterData.CustomerCategory') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<CustomerCategoryRow>();
}