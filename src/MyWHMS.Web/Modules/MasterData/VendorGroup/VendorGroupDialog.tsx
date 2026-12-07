import { EntityDialog } from "@serenity-is/corelib";
import { VendorGroupForm, VendorGroupRow, VendorGroupService } from "../../ServerTypes/MasterData";

export class VendorGroupDialog extends EntityDialog<VendorGroupRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return VendorGroupForm.formKey; }
    protected override getRowDefinition() { return VendorGroupRow; }
    protected override getService() { return VendorGroupService.baseUrl; }

    protected form = new VendorGroupForm(this);
}
