import { fieldsProxy } from "@serenity-is/corelib";

export interface TaxRow {
    Id?: number;
    Name?: string;
    Description?: string;
    Percentage?: number;
    PercentageText?: string;
}

export abstract class TaxRow {
    static readonly idProperty = 'Id';
    static readonly nameProperty = 'Name';
    static readonly localTextPrefix = 'Settings.Tax';
    static readonly deletePermission = 'Settings:Manage';
    static readonly insertPermission = 'Settings:Manage';
    static readonly readPermission = 'Settings:Read';
    static readonly updatePermission = 'Settings:Manage';

    static readonly Fields = fieldsProxy<TaxRow>();
}