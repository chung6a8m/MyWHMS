import { ServiceRequest } from "@serenity-is/corelib";

export interface StockAdjustmentRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}