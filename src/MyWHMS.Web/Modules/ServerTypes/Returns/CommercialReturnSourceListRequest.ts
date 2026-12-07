import { ServiceRequest } from "@serenity-is/corelib";

export interface CommercialReturnSourceListRequest extends ServiceRequest {
    Kind?: string;
    ContainsText?: string;
    Skip?: number;
    Take?: number;
}