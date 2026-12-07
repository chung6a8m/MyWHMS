import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { ProductRow } from "./ProductRow";

export interface ProductColumns {
    Id: Column<ProductRow>;
    Number: Column<ProductRow>;
    Name: Column<ProductRow>;
    Description: Column<ProductRow>;
    Physical: Column<ProductRow>;
    UnitPriceDisplay: Column<ProductRow>;
    BaseUnitMeasureName: Column<ProductRow>;
    ProductGroupName: Column<ProductRow>;
}

export class ProductColumns extends ColumnsBase<ProductRow> {
    static readonly columnsKey = 'MasterData.Product';
    static readonly Fields = fieldsProxy<ProductColumns>();
}