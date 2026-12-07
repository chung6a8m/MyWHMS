import { EntityDialog } from "@serenity-is/corelib";
import { CustomerCategoryForm, CustomerCategoryRow, CustomerCategoryService } from "../../ServerTypes/MasterData";

export class CustomerCategoryDialog extends EntityDialog<CustomerCategoryRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return CustomerCategoryForm.formKey; }
    protected override getRowDefinition() { return CustomerCategoryRow; }
    protected override getService() { return CustomerCategoryService.baseUrl; }

    protected form = new CustomerCategoryForm(this);
}
