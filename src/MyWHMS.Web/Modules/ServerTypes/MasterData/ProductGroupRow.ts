import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface ProductGroupRow {
    Id?: number;
    Name?: string;
    Description?: string;
}

export abstract class ProductGroupRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.ProductGroup';
    static readonly lookupKey = 'MasterData.ProductGroup';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<ProductGroupRow>('MasterData.ProductGroup') }
    static async getLookupAsync() { return getLookupAsync<ProductGroupRow>('MasterData.ProductGroup') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<ProductGroupRow>();
}