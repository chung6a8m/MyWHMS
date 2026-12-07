import { ServiceRequest } from "@serenity-is/corelib";
import { PurchaseOrderLineRequest } from "./PurchaseOrderLineRequest";

export interface PurchaseOrderSaveRequest extends ServiceRequest {
    WarehouseId?: number;
    VendorId?: number;
    OrderDate?: string;
    TaxId?: number;
    Lines?: PurchaseOrderLineRequest[];
    Id?: string;
    Revision?: string;
}