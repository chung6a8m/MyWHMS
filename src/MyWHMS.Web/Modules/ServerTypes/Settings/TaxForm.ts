import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";
import { ExactDecimalEditor } from "../../Common/DecimalInput/ExactDecimalEditor";

export interface TaxForm {
    Name: StringEditor;
    Description: StringEditor;
    PercentageText: ExactDecimalEditor;
}

export class TaxForm extends PrefixedContext {
    static readonly formKey = 'Settings.Tax';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!TaxForm.init) {
            TaxForm.init = true;

            initFormType(TaxForm, [
                'Name', StringEditor,
                'Description', StringEditor,
                'PercentageText', ExactDecimalEditor
            ]);
        }
    }
}