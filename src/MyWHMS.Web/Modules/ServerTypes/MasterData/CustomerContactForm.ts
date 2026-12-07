import { initFormType, LookupEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface CustomerContactForm {
    Name: StringEditor;
    Description: StringEditor;
    JobTitle: StringEditor;
    PhoneNumber: StringEditor;
    EmailAddress: StringEditor;
    CustomerId: LookupEditor;
}

export class CustomerContactForm extends PrefixedContext {
    static readonly formKey = 'MasterData.CustomerContact';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!CustomerContactForm.init) {
            CustomerContactForm.init = true;

            initFormType(CustomerContactForm, [
                'Name', StringEditor,
                'Description', StringEditor,
                'JobTitle', StringEditor,
                'PhoneNumber', StringEditor,
                'EmailAddress', StringEditor,
                'CustomerId', LookupEditor
            ]);
        }
    }
}