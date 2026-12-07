import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface UnitMeasureForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class UnitMeasureForm extends PrefixedContext {
    static readonly formKey = 'MasterData.UnitMeasure';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!UnitMeasureForm.init) {
            UnitMeasureForm.init = true;

            initFormType(UnitMeasureForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}