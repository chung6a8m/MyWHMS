import { ServiceRequest } from "@serenity-is/corelib";

export interface CommercialReturnOperationRequest extends ServiceRequest {
    OperationId?: string;
    Reason?: string;
    Id?: string;
    Revision?: string;
}