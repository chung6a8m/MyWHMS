import { EntityDialog } from "@serenity-is/corelib";
import { ProductUnitConversionForm, ProductUnitConversionRow, ProductUnitConversionService } from "../../ServerTypes/MasterData";

export class ProductUnitConversionDialog extends EntityDialog<ProductUnitConversionRow, any> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getFormKey() { return ProductUnitConversionForm.formKey; }
    protected override getRowDefinition() { return ProductUnitConversionRow; }
    protected override getService() { return ProductUnitConversionService.baseUrl; }

    protected form = new ProductUnitConversionForm(this);
}
