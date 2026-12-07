import { fieldsProxy, getLookup, getLookupAsync } from "@serenity-is/corelib";

export interface ProductRow {
    Id?: number;
    Number?: string;
    Name?: string;
    Description?: string;
    Physical?: boolean;
    UnitPrice?: number;
    UnitPriceText?: string;
    UnitPriceDisplay?: string;
    BaseUnitMeasureId?: number;
    ProductGroupId?: number;
    BaseUnitMeasureName?: string;
    ProductGroupName?: string;
}

export abstract class ProductRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'MasterData.Product';
    static readonly lookupKey = 'MasterData.Product';

    /** [DEPRECATED] use getLookupAsync instead */
    static getLookup() { return getLookup<ProductRow>('MasterData.Product') }
    static async getLookupAsync() { return getLookupAsync<ProductRow>('MasterData.Product') }

    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<ProductRow>();
}