import { EntityDialog } from "@serenity-is/corelib";
import { CustomerGroupForm, CustomerGroupRow, CustomerGroupService } from "../../ServerTypes/MasterData";

export class CustomerGroupDialog extends EntityDialog<CustomerGroupRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return CustomerGroupForm.formKey; }
    protected override getRowDefinition() { return CustomerGroupRow; }
    protected override getService() { return CustomerGroupService.baseUrl; }

    protected form = new CustomerGroupForm(this);
}
