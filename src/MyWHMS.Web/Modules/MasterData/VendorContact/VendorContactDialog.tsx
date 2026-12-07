import { EntityDialog } from "@serenity-is/corelib";
import { VendorContactForm, VendorContactRow, VendorContactService } from "../../ServerTypes/MasterData";

export class VendorContactDialog extends EntityDialog<VendorContactRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return VendorContactForm.formKey; }
    protected override getRowDefinition() { return VendorContactRow; }
    protected override getService() { return VendorContactService.baseUrl; }

    protected form = new VendorContactForm(this);
}
