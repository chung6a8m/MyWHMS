import { ServiceRequest } from "@serenity-is/corelib";

export interface SalesDeliveryOperationRequest extends ServiceRequest {
    OperationId?: string;
    Reason?: string;
    Id?: string;
    Revision?: string;
}