import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { VendorCategoryColumns, VendorCategoryRow, VendorCategoryService } from "../../ServerTypes/MasterData";
import { VendorCategoryDialog } from "./VendorCategoryDialog";

export class VendorCategoryGrid extends ExcelExportGrid<VendorCategoryRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return VendorCategoryColumns.columnsKey; }
    protected override getDialogType() { return VendorCategoryDialog; }
    protected override getRowDefinition() { return VendorCategoryRow; }
    protected override getService() { return VendorCategoryService.baseUrl; }
}
