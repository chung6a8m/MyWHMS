import { EntityGrid } from "@serenity-is/corelib";
import { CustomerGroupColumns, CustomerGroupRow, CustomerGroupService } from "../../ServerTypes/MasterData";
import { CustomerGroupDialog } from "./CustomerGroupDialog";

export class CustomerGroupGrid extends EntityGrid<CustomerGroupRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return CustomerGroupColumns.columnsKey; }
    protected override getDialogType() { return CustomerGroupDialog; }
    protected override getRowDefinition() { return CustomerGroupRow; }
    protected override getService() { return CustomerGroupService.baseUrl; }
}
