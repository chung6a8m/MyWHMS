import { EntityGrid } from "@serenity-is/corelib";
import { CustomerContactColumns, CustomerContactRow, CustomerContactService } from "../../ServerTypes/MasterData";
import { CustomerContactDialog } from "./CustomerContactDialog";

export class CustomerContactGrid extends EntityGrid<CustomerContactRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return CustomerContactColumns.columnsKey; }
    protected override getDialogType() { return CustomerContactDialog; }
    protected override getRowDefinition() { return CustomerContactRow; }
    protected override getService() { return CustomerContactService.baseUrl; }
}
