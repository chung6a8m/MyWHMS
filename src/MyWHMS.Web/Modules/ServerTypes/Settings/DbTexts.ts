import { proxyTexts } from "@serenity-is/corelib";

export const SettingsDbTexts: {
    asKey(): typeof SettingsDbTexts;
    asTry(): typeof SettingsDbTexts;
    CompanySettings: {
        asKey(): typeof SettingsDbTexts.CompanySettings;
        asTry(): typeof SettingsDbTexts.CompanySettings;
        readonly BaseCurrency: string;
        readonly BusinessTimeZone: string;
        readonly City: string;
        readonly Country: string;
        readonly Description: string;
        readonly DisplayDecimals: string;
        readonly EmailAddress: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly FaxNumber: string;
        readonly Id: string;
        readonly Name: string;
        readonly PhoneNumber: string;
        readonly State: string;
        readonly Street: string;
        readonly Website: string;
        readonly ZipCode: string;
    };
    NumberSequence: {
        asKey(): typeof SettingsDbTexts.NumberSequence;
        asTry(): typeof SettingsDbTexts.NumberSequence;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly LastValue: string;
        readonly Prefix: string;
        readonly SequenceKey: string;
    };
    Tax: {
        asKey(): typeof SettingsDbTexts.Tax;
        asTry(): typeof SettingsDbTexts.Tax;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
        readonly Percentage: string;
        readonly PercentageText: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.Settings.', {
    CompanySettings: {},
    NumberSequence: {},
    Tax: {}
}) as any;