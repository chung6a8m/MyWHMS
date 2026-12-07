import { EntityDialog } from "@serenity-is/corelib";
import { ProductGroupForm, ProductGroupRow, ProductGroupService } from "../../ServerTypes/MasterData";

export class ProductGroupDialog extends EntityDialog<ProductGroupRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return ProductGroupForm.formKey; }
    protected override getRowDefinition() { return ProductGroupRow; }
    protected override getService() { return ProductGroupService.baseUrl; }

    protected form = new ProductGroupForm(this);
}
