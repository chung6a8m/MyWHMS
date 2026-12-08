import { proxyTexts } from "@serenity-is/corelib";

export const PersonalProfileTexts: {
    asKey(): typeof PersonalProfileTexts;
    asTry(): typeof PersonalProfileTexts;
    readonly Avatar: string;
    readonly AvatarFile: string;
    readonly AvatarSaved: string;
    readonly CompanyLabel: string;
    readonly Export: string;
    readonly FirstName: string;
    readonly InvalidAvatar: string;
    readonly InvalidProfile: string;
    readonly LastName: string;
    readonly Password: string;
    readonly RequestFailed: string;
    readonly Save: string;
    readonly Saved: string;
    readonly Title: string;
    readonly UploadAvatar: string;
} = /*#__PURE__*/ proxyTexts({}, 'Site.PersonalProfile.', {}) as any;