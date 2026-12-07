import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { CompanySettingsRow } from "./CompanySettingsRow";

export interface CompanySettingsColumns {
    Id: Column<CompanySettingsRow>;
    Name: Column<CompanySettingsRow>;
    Description: Column<CompanySettingsRow>;
    BaseCurrency: Column<CompanySettingsRow>;
    DisplayDecimals: Column<CompanySettingsRow>;
    BusinessTimeZone: Column<CompanySettingsRow>;
    Street: Column<CompanySettingsRow>;
    City: Column<CompanySettingsRow>;
    State: Column<CompanySettingsRow>;
    ZipCode: Column<CompanySettingsRow>;
    Country: Column<CompanySettingsRow>;
    PhoneNumber: Column<CompanySettingsRow>;
    FaxNumber: Column<CompanySettingsRow>;
    EmailAddress: Column<CompanySettingsRow>;
    Website: Column<CompanySettingsRow>;
}

export class CompanySettingsColumns extends ColumnsBase<CompanySettingsRow> {
    static readonly columnsKey = 'Settings.CompanySettings';
    static readonly Fields = fieldsProxy<CompanySettingsColumns>();
}