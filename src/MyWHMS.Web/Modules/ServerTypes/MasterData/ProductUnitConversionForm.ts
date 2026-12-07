import { initFormType, LookupEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface ProductUnitConversionForm {
    ProductId: LookupEditor;
    UnitMeasureId: LookupEditor;
    FactorText: StringEditor;
}

export class ProductUnitConversionForm extends PrefixedContext {
    static readonly formKey = 'MasterData.ProductUnitConversion';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!ProductUnitConversionForm.init) {
            ProductUnitConversionForm.init = true;

            initFormType(ProductUnitConversionForm, [
                'ProductId', LookupEditor,
                'UnitMeasureId', LookupEditor,
                'FactorText', StringEditor
            ]);
        }
    }
}