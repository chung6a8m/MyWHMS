import { EntityDialog } from "@serenity-is/corelib";
import { VendorForm, VendorRow, VendorService } from "../../ServerTypes/MasterData";

export class VendorDialog extends EntityDialog<VendorRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return VendorForm.formKey; }
    protected override getRowDefinition() { return VendorRow; }
    protected override getService() { return VendorService.baseUrl; }

    protected form = new VendorForm(this);
}
