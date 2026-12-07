import { EntityDialog } from "@serenity-is/corelib";
import { TaxForm, TaxRow, TaxService } from "../../ServerTypes/Settings";

export class TaxDialog extends EntityDialog<TaxRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Settings.");

    protected override getFormKey() { return TaxForm.formKey; }
    protected override getRowDefinition() { return TaxRow; }
    protected override getService() { return TaxService.baseUrl; }

    protected form = new TaxForm(this);
}
