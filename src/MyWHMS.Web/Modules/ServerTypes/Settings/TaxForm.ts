import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface TaxForm {
    Name: StringEditor;
    Description: StringEditor;
    PercentageText: StringEditor;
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
                'PercentageText', StringEditor
            ]);
        }
    }
}