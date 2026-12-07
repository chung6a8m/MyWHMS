import { ServiceRequest } from "@serenity-is/corelib";

export interface WarehouseReportRequest extends ServiceRequest {
    Report?: string;
    WarehouseId?: number;
    FromDate?: string;
    ToDate?: string;
    ContainsText?: string;
    Skip?: number;
    Take?: number;
}