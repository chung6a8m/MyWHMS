import { ServiceResponse } from "@serenity-is/corelib";
import { PurchaseReceiptAmountView } from "./PurchaseReceiptAmountView";

export interface PurchaseReceiptCommandResponse extends ServiceResponse {
    OperationId?: string;
    Replayed?: boolean;
    Amounts?: PurchaseReceiptAmountView[];
    Id?: string;
    Revision?: string;
    State?: number;
}