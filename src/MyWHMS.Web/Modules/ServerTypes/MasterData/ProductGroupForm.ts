import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface ProductGroupForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class ProductGroupForm extends PrefixedContext {
    static readonly formKey = 'MasterData.ProductGroup';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!ProductGroupForm.init) {
            ProductGroupForm.init = true;

            initFormType(ProductGroupForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}