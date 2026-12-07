import { ServiceRequest } from "@serenity-is/corelib";

export interface CommercialReturnRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}