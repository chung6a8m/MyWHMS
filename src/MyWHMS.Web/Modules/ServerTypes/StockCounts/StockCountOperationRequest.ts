import { ServiceRequest } from "@serenity-is/corelib";

export interface StockCountOperationRequest extends ServiceRequest {
    OperationId?: string;
    Reason?: string;
    Id?: string;
    Revision?: string;
}