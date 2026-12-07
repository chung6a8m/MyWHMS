import { initFormType, LookupEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface CustomerForm {
    Name: StringEditor;
    Description: StringEditor;
    Street: StringEditor;
    City: StringEditor;
    State: StringEditor;
    ZipCode: StringEditor;
    Country: StringEditor;
    PhoneNumber: StringEditor;
    FaxNumber: StringEditor;
    EmailAddress: StringEditor;
    Website: StringEditor;
    WhatsApp: StringEditor;
    LinkedIn: StringEditor;
    Facebook: StringEditor;
    Instagram: StringEditor;
    TwitterX: StringEditor;
    TikTok: StringEditor;
    CustomerGroupId: LookupEditor;
    CustomerCategoryId: LookupEditor;
}

export class CustomerForm extends PrefixedContext {
    static readonly formKey = 'MasterData.Customer';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!CustomerForm.init) {
            CustomerForm.init = true;

            initFormType(CustomerForm, [
                'Name', StringEditor,
                'Description', StringEditor,
                'Street', StringEditor,
                'City', StringEditor,
                'State', StringEditor,
                'ZipCode', StringEditor,
                'Country', StringEditor,
                'PhoneNumber', StringEditor,
                'FaxNumber', StringEditor,
                'EmailAddress', StringEditor,
                'Website', StringEditor,
                'WhatsApp', StringEditor,
                'LinkedIn', StringEditor,
                'Facebook', StringEditor,
                'Instagram', StringEditor,
                'TwitterX', StringEditor,
                'TikTok', StringEditor,
                'CustomerGroupId', LookupEditor,
                'CustomerCategoryId', LookupEditor
            ]);
        }
    }
}