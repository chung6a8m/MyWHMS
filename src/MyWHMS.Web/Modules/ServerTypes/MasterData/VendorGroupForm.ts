import { initFormType, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface VendorGroupForm {
    Name: StringEditor;
    Description: StringEditor;
}

export class VendorGroupForm extends PrefixedContext {
    static readonly formKey = 'MasterData.VendorGroup';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!VendorGroupForm.init) {
            VendorGroupForm.init = true;

            initFormType(VendorGroupForm, [
                'Name', StringEditor,
                'Description', StringEditor
            ]);
        }
    }
}