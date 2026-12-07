import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface CustomerCategoryForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class CustomerCategoryForm extends PrefixedContext {
    static readonly formKey = 'MasterData.CustomerCategory';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!CustomerCategoryForm.init) {
            CustomerCategoryForm.init = true;

            initFormType(CustomerCategoryForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}