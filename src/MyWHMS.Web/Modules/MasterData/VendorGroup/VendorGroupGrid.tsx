import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { VendorGroupColumns, VendorGroupRow, VendorGroupService } from "../../ServerTypes/MasterData";
import { VendorGroupDialog } from "./VendorGroupDialog";

export class VendorGroupGrid extends ExcelExportGrid<VendorGroupRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return VendorGroupColumns.columnsKey; }
    protected override getDialogType() { return VendorGroupDialog; }
    protected override getRowDefinition() { return VendorGroupRow; }
    protected override getService() { return VendorGroupService.baseUrl; }
}
