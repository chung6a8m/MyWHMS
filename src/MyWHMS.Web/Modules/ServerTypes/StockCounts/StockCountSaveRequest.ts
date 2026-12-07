import { ServiceRequest } from "@serenity-is/corelib";
import { StockCountLineRequest } from "./StockCountLineRequest";

export interface StockCountSaveRequest extends ServiceRequest {
    WarehouseId?: number;
    DocumentDate?: string;
    Lines?: StockCountLineRequest[];
    Id?: string;
    Revision?: string;
}