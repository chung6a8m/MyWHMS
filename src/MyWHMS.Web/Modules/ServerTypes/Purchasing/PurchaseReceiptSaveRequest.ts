import { ServiceRequest } from "@serenity-is/corelib";
import { PurchaseReceiptLineRequest } from "./PurchaseReceiptLineRequest";

export interface PurchaseReceiptSaveRequest extends ServiceRequest {
    PurchaseOrderId?: string;
    DocumentDate?: string;
    Lines?: PurchaseReceiptLineRequest[];
    Id?: string;
    Revision?: string;
}