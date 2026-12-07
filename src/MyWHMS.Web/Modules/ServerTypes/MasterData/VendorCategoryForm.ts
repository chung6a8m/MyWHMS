import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface VendorCategoryForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class VendorCategoryForm extends PrefixedContext {
    static readonly formKey = 'MasterData.VendorCategory';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!VendorCategoryForm.init) {
            VendorCategoryForm.init = true;

            initFormType(VendorCategoryForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}