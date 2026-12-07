import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface CustomerGroupForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class CustomerGroupForm extends PrefixedContext {
    static readonly formKey = 'MasterData.CustomerGroup';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!CustomerGroupForm.init) {
            CustomerGroupForm.init = true;

            initFormType(CustomerGroupForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}