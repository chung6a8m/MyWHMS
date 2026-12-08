import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { ProductUnitConversionColumns, ProductUnitConversionRow, ProductUnitConversionService } from "../../ServerTypes/MasterData";
import { ProductUnitConversionDialog } from "./ProductUnitConversionDialog";

export class ProductUnitConversionGrid extends ExcelExportGrid<ProductUnitConversionRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return ProductUnitConversionColumns.columnsKey; }
    protected override getDialogType() { return ProductUnitConversionDialog; }
    protected override getRowDefinition() { return ProductUnitConversionRow; }
    protected override getService() { return ProductUnitConversionService.baseUrl; }
}
