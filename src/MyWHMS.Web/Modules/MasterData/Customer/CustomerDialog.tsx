import { EntityDialog } from "@serenity-is/corelib";
import { CustomerForm, CustomerRow, CustomerService } from "../../ServerTypes/MasterData";

export class CustomerDialog extends EntityDialog<CustomerRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return CustomerForm.formKey; }
    protected override getRowDefinition() { return CustomerRow; }
    protected override getService() { return CustomerService.baseUrl; }

    protected form = new CustomerForm(this);
}
