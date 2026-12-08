import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { ProductColumns, ProductRow, ProductService } from "../../ServerTypes/MasterData";
import { ProductDialog } from "./ProductDialog";

export class ProductGrid extends ExcelExportGrid<ProductRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return ProductColumns.columnsKey; }
    protected override getDialogType() { return ProductDialog; }
    protected override getRowDefinition() { return ProductRow; }
    protected override getService() { return ProductService.baseUrl; }
}
