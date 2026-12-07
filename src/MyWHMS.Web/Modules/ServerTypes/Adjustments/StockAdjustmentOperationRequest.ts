import { ServiceRequest } from "@serenity-is/corelib";

export interface StockAdjustmentOperationRequest extends ServiceRequest {
    OperationId?: string;
    Reason?: string;
    Id?: string;
    Revision?: string;
}