import { EntityDialog } from "@serenity-is/corelib";
import { VendorCategoryForm, VendorCategoryRow, VendorCategoryService } from "../../ServerTypes/MasterData";

export class VendorCategoryDialog extends EntityDialog<VendorCategoryRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return VendorCategoryForm.formKey; }
    protected override getRowDefinition() { return VendorCategoryRow; }
    protected override getService() { return VendorCategoryService.baseUrl; }

    protected form = new VendorCategoryForm(this);
}
