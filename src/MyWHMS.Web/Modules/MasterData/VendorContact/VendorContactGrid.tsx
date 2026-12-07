import { EntityGrid } from "@serenity-is/corelib";
import { VendorContactColumns, VendorContactRow, VendorContactService } from "../../ServerTypes/MasterData";
import { VendorContactDialog } from "./VendorContactDialog";

export class VendorContactGrid extends EntityGrid<VendorContactRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return VendorContactColumns.columnsKey; }
    protected override getDialogType() { return VendorContactDialog; }
    protected override getRowDefinition() { return VendorContactRow; }
    protected override getService() { return VendorContactService.baseUrl; }
}
