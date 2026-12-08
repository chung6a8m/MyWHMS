import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { CustomerGroupColumns, CustomerGroupRow, CustomerGroupService } from "../../ServerTypes/MasterData";
import { CustomerGroupDialog } from "./CustomerGroupDialog";

export class CustomerGroupGrid extends ExcelExportGrid<CustomerGroupRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return CustomerGroupColumns.columnsKey; }
    protected override getDialogType() { return CustomerGroupDialog; }
    protected override getRowDefinition() { return CustomerGroupRow; }
    protected override getService() { return CustomerGroupService.baseUrl; }
}
