import { fieldsProxy } from "@serenity-is/corelib";

export interface CompanySettingsRow {
    Id?: number;
    Name?: string;
    Description?: string;
    BaseCurrency?: string;
    DisplayDecimals?: number;
    BusinessTimeZone?: string;
    Street?: string;
    City?: string;
    State?: string;
    ZipCode?: string;
    Country?: string;
    PhoneNumber?: string;
    FaxNumber?: string;
    EmailAddress?: string;
    Website?: string;
}

export abstract class CompanySettingsRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'Settings.CompanySettings';
    static readonly deletePermission = 'DENY';
    static readonly insertPermission = 'DENY';
    static readonly readPermission = 'Settings:Read';
    static readonly updatePermission = 'Settings:Manage';

    static readonly Fields = fieldsProxy<CompanySettingsRow>();
}