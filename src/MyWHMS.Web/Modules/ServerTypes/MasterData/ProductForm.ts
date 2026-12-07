import { BooleanEditor, initFormType, LookupEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";
import { ExactDecimalEditor } from "../../Common/DecimalInput/ExactDecimalEditor";

export interface ProductForm {
    Name: StringEditor;
    Description: StringEditor;
    Physical: BooleanEditor;
    UnitPriceText: ExactDecimalEditor;
    BaseUnitMeasureId: LookupEditor;
    ProductGroupId: LookupEditor;
}

export class ProductForm extends PrefixedContext {
    static readonly formKey = 'MasterData.Product';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!ProductForm.init) {
            ProductForm.init = true;

            initFormType(ProductForm, [
                'Name', StringEditor,
                'Description', StringEditor,
                'Physical', BooleanEditor,
                'UnitPriceText', ExactDecimalEditor,
                'BaseUnitMeasureId', LookupEditor,
                'ProductGroupId', LookupEditor
            ]);
        }
    }
}