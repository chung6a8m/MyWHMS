import { ServiceResponse } from "@serenity-is/corelib";
import { StockAdjustmentAuditView } from "./StockAdjustmentAuditView";
import { StockAdjustmentLineView } from "./StockAdjustmentLineView";
import { StockAdjustmentRow } from "./StockAdjustmentRow";

export interface StockAdjustmentDetails extends ServiceResponse {
    Entity?: StockAdjustmentRow;
    Lines?: StockAdjustmentLineView[];
    Audit?: StockAdjustmentAuditView[];
}