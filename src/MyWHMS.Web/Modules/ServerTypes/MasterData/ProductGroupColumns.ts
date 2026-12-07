import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { ProductGroupRow } from "./ProductGroupRow";

export interface ProductGroupColumns {
    Id: Column<ProductGroupRow>;
    Name: Column<ProductGroupRow>;
    Description: Column<ProductGroupRow>;
}

export class ProductGroupColumns extends ColumnsBase<ProductGroupRow> {
    static readonly columnsKey = 'MasterData.ProductGroup';
    static readonly Fields = fieldsProxy<ProductGroupColumns>();
}