import { ServiceRequest } from "@serenity-is/corelib";

export interface CommercialReturnSourceRequest extends ServiceRequest {
    Kind?: string;
    SourceId?: string;
    ReturnId?: string;
}