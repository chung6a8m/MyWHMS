import { EntityDialog } from "@serenity-is/corelib";
import { WarehouseForm, WarehouseRow, WarehouseService } from "../../ServerTypes/MasterData";

export class WarehouseDialog extends EntityDialog<WarehouseRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return WarehouseForm.formKey; }
    protected override getRowDefinition() { return WarehouseRow; }
    protected override getService() { return WarehouseService.baseUrl; }

    protected form = new WarehouseForm(this);
}
