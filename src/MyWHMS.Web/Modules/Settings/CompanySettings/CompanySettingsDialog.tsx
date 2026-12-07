import { EntityDialog } from "@serenity-is/corelib";
import { CompanySettingsForm, CompanySettingsRow, CompanySettingsService } from "../../ServerTypes/Settings";

export class CompanySettingsDialog extends EntityDialog<CompanySettingsRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Settings.");

    protected override getFormKey() { return CompanySettingsForm.formKey; }
    protected override getRowDefinition() { return CompanySettingsRow; }
    protected override getService() { return CompanySettingsService.baseUrl; }

    protected form = new CompanySettingsForm(this);
}
