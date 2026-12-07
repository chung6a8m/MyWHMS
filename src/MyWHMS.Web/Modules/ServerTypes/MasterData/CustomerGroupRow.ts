import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface CustomerGroupRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class CustomerGroupRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.CustomerGroup';
    static readonly lookupKey = 'MasterData.CustomerGroup';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<CustomerGroupRow>('MasterData.CustomerGroup') }
    static async getLookupAsync() { return getLookupAsync<CustomerGroupRow>('MasterData.CustomerGroup') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<CustomerGroupRow>();
}