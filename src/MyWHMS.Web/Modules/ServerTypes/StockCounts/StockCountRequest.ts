import { ServiceRequest } from "@serenity-is/corelib";

export interface StockCountRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}