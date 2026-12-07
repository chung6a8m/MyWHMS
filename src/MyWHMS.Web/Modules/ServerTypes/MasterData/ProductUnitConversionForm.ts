import { initFormType, LookupEditor, PrefixedContext } from "@serenity-is/corelib";
import { ExactDecimalEditor } from "../../Common/DecimalInput/ExactDecimalEditor";

export interface ProductUnitConversionForm {
    ProductId: LookupEditor;
    UnitMeasureId: LookupEditor;
    FactorText: ExactDecimalEditor;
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
                'FactorText', ExactDecimalEditor
            ]);
        }
    }
}