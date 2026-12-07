import { initFormType, IntegerEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface NumberSequenceForm {
    SequenceKey: StringEditor;
    Prefix: StringEditor;
    LastValue: IntegerEditor;
}

export class NumberSequenceForm extends PrefixedContext {
    static readonly formKey = 'Settings.NumberSequence';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!NumberSequenceForm.init) {
            NumberSequenceForm.init = true;

            initFormType(NumberSequenceForm, [
                'SequenceKey', StringEditor,
                'Prefix', StringEditor,
                'LastValue', IntegerEditor
            ]);
        }
    }
}