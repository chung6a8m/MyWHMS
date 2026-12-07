import { ServiceRequest } from "@serenity-is/corelib";

export interface PurchaseReceiptOperationRequest extends ServiceRequest {
    OperationId?: string;
    Reason?: string;
    Id?: string;
    Revision?: string;
}