import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { ProductGroupColumns, ProductGroupRow, ProductGroupService } from "../../ServerTypes/MasterData";
import { ProductGroupDialog } from "./ProductGroupDialog";

export class ProductGroupGrid extends ExcelExportGrid<ProductGroupRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return ProductGroupColumns.columnsKey; }
    protected override getDialogType() { return ProductGroupDialog; }
    protected override getRowDefinition() { return ProductGroupRow; }
    protected override getService() { return ProductGroupService.baseUrl; }
}
