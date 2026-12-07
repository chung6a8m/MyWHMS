import { ServiceRequest } from "@serenity-is/corelib";
import { SalesOrderLineRequest } from "./SalesOrderLineRequest";

export interface SalesOrderSaveRequest extends ServiceRequest {
    WarehouseId?: number;
    CustomerId?: number;
    OrderDate?: string;
    TaxId?: number;
    Lines?: SalesOrderLineRequest[];
    Id?: string;
    Revision?: string;
}