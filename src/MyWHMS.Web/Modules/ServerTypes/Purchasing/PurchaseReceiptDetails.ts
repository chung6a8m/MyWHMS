import { ServiceResponse } from "@serenity-is/corelib";
import { PurchaseReceiptLineView } from "./PurchaseReceiptLineView";
import { PurchaseReceiptRow } from "./PurchaseReceiptRow";

export interface PurchaseReceiptDetails extends ServiceResponse {
    Entity?: PurchaseReceiptRow;
    Lines?: PurchaseReceiptLineView[];
    OrderOpen?: boolean;
}