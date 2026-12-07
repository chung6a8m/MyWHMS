import { initFormType, LookupEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface VendorForm {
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
    VendorGroupId: LookupEditor;
    VendorCategoryId: LookupEditor;
}

export class VendorForm extends PrefixedContext {
    static readonly formKey = 'MasterData.Vendor';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!VendorForm.init) {
            VendorForm.init = true;

            initFormType(VendorForm, [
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
                'VendorGroupId', LookupEditor,
                'VendorCategoryId', LookupEditor
            ]);
        }
    }
}