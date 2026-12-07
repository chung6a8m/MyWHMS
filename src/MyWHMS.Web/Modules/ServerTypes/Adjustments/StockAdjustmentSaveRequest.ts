import { ServiceRequest } from "@serenity-is/corelib";
import { StockAdjustmentLineRequest } from "./StockAdjustmentLineRequest";

export interface StockAdjustmentSaveRequest extends ServiceRequest {
    Kind?: number;
    DocumentDate?: string;
    ScrapWarehouseId?: number;
    Reason?: string;
    Lines?: StockAdjustmentLineRequest[];
    Id?: string;
    Revision?: string;
}