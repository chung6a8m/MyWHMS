import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { ExactDecimalFormatter } from "../../Common/DecimalInput/ExactDecimalFormatter";
import { ProductUnitConversionRow } from "./ProductUnitConversionRow";

export interface ProductUnitConversionColumns {
    Id: Column<ProductUnitConversionRow>;
    ProductNumber: Column<ProductUnitConversionRow>;
    UnitMeasureName: Column<ProductUnitConversionRow>;
    FactorText: Column<ProductUnitConversionRow>;
}

export class ProductUnitConversionColumns extends ColumnsBase<ProductUnitConversionRow> {
    static readonly columnsKey = 'MasterData.ProductUnitConversion';
    static readonly Fields = fieldsProxy<ProductUnitConversionColumns>();
}

[ExactDecimalFormatter]; // referenced types