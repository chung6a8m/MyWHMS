import { fieldsProxy } from "@serenity-is/corelib";

export interface ProductUnitConversionRow {
    Id?: number;
    ProductId?: number;
    UnitMeasureId?: number;
    Factor?: number;
    FactorText?: string;
    ProductNumber?: string;
    UnitMeasureName?: string;
}

export abstract class ProductUnitConversionRow {
    static readonly idProperty = 'Id';
    static readonly localTextPrefix = 'MasterData.ProductUnitConversion';
    static readonly deletePermission = 'MasterData:Manage';
    static readonly insertPermission = 'MasterData:Manage';
    static readonly readPermission = 'MasterData:Read';
    static readonly updatePermission = 'MasterData:Manage';

    static readonly Fields = fieldsProxy<ProductUnitConversionRow>();
}