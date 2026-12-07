import { EntityGrid } from "@serenity-is/corelib";
import { VendorColumns, VendorRow, VendorService } from "../../ServerTypes/MasterData";
import { VendorDialog } from "./VendorDialog";

export class VendorGrid extends EntityGrid<VendorRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return VendorColumns.columnsKey; }
    protected override getDialogType() { return VendorDialog; }
    protected override getRowDefinition() { return VendorRow; }
    protected override getService() { return VendorService.baseUrl; }
}
