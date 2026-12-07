import { EntityDialog } from "@serenity-is/corelib";
import { CustomerContactForm, CustomerContactRow, CustomerContactService } from "../../ServerTypes/MasterData";

export class CustomerContactDialog extends EntityDialog<CustomerContactRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return CustomerContactForm.formKey; }
    protected override getRowDefinition() { return CustomerContactRow; }
    protected override getService() { return CustomerContactService.baseUrl; }

    protected form = new CustomerContactForm(this);
}
