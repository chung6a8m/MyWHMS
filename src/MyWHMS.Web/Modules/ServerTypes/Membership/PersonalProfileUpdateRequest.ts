import { ServiceRequest } from "@serenity-is/corelib";

export interface PersonalProfileUpdateRequest extends ServiceRequest {
    FirstName?: string;
    LastName?: string;
    CompanyLabel?: string;
}