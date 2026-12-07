import { ServiceRequest } from "@serenity-is/corelib";
import { SalesDeliveryLineRequest } from "./SalesDeliveryLineRequest";

export interface SalesDeliverySaveRequest extends ServiceRequest {
    SalesOrderId?: string;
    DocumentDate?: string;
    Lines?: SalesDeliveryLineRequest[];
    Id?: string;
    Revision?: string;
}