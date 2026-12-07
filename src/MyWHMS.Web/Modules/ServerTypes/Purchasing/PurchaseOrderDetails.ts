import { ServiceResponse } from "@serenity-is/corelib";
import { PurchaseOrderLineView } from "./PurchaseOrderLineView";
import { PurchaseOrderRow } from "./PurchaseOrderRow";

export interface PurchaseOrderDetails extends ServiceResponse {
    Entity?: PurchaseOrderRow;
    Lines?: PurchaseOrderLineView[];
    HasOpenReceipts?: boolean;
}