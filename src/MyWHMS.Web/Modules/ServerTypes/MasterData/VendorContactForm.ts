import { initFormType, LookupEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface VendorContactForm {
    Name: StringEditor;
    Description: StringEditor;
    JobTitle: StringEditor;
    PhoneNumber: StringEditor;
    EmailAddress: StringEditor;
    VendorId: LookupEditor;
}

export class VendorContactForm extends PrefixedContext {
    static readonly formKey = 'MasterData.VendorContact';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!VendorContactForm.init) {
            VendorContactForm.init = true;

            initFormType(VendorContactForm, [
                'Name', StringEditor,
                'Description', StringEditor,
                'JobTitle', StringEditor,
                'PhoneNumber', StringEditor,
                'EmailAddress', StringEditor,
                'VendorId', LookupEditor
            ]);
        }
    }
}