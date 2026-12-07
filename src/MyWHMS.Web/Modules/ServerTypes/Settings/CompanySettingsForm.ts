import { initFormType, IntegerEditor, PrefixedContext, StringEditor } from "@serenity-is/corelib";

export interface CompanySettingsForm {
    Name: StringEditor;
    Description: StringEditor;
    BaseCurrency: StringEditor;
    DisplayDecimals: IntegerEditor;
    BusinessTimeZone: StringEditor;
    Street: StringEditor;
    City: StringEditor;
    State: StringEditor;
    ZipCode: StringEditor;
    Country: StringEditor;
    PhoneNumber: StringEditor;
    FaxNumber: StringEditor;
    EmailAddress: StringEditor;
    Website: StringEditor;
}

export class CompanySettingsForm extends PrefixedContext {
    static readonly formKey = 'Settings.CompanySettings';
    declare private static init: boolean;

    constructor(...args: ConstructorParameters<typeof PrefixedContext>) {
        super(...args);

        if (!CompanySettingsForm.init) {
            CompanySettingsForm.init = true;

            initFormType(CompanySettingsForm, [
                'Name', StringEditor,
                'Description', StringEditor,
                'BaseCurrency', StringEditor,
                'DisplayDecimals', IntegerEditor,
                'BusinessTimeZone', StringEditor,
                'Street', StringEditor,
                'City', StringEditor,
                'State', StringEditor,
                'ZipCode', StringEditor,
                'Country', StringEditor,
                'PhoneNumber', StringEditor,
                'FaxNumber', StringEditor,
                'EmailAddress', StringEditor,
                'Website', StringEditor
            ]);
        }
    }
}