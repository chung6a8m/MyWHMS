import { ServiceResponse } from "@serenity-is/corelib";

export interface PersonalProfileDetails extends ServiceResponse {
    FirstName?: string;
    LastName?: string;
    CompanyLabel?: string;
    HasAvatar?: boolean;
}