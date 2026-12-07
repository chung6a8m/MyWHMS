import { EntityGrid } from "@serenity-is/corelib";
import { ProductUnitConversionColumns, ProductUnitConversionRow, ProductUnitConversionService } from "../../ServerTypes/MasterData";
import { ProductUnitConversionDialog } from "./ProductUnitConversionDialog";

export class ProductUnitConversionGrid extends EntityGrid<ProductUnitConversionRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return ProductUnitConversionColumns.columnsKey; }
    protected override getDialogType() { return ProductUnitConversionDialog; }
    protected override getRowDefinition() { return ProductUnitConversionRow; }
    protected override getService() { return ProductUnitConversionService.baseUrl; }
}
