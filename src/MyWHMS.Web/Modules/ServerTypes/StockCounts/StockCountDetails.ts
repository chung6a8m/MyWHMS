import { ServiceResponse } from "@serenity-is/corelib";
import { StockCountAuditView } from "./StockCountAuditView";
import { StockCountLineView } from "./StockCountLineView";
import { StockCountRow } from "./StockCountRow";

export interface StockCountDetails extends ServiceResponse {
    Entity?: StockCountRow;
    Lines?: StockCountLineView[];
    Audit?: StockCountAuditView[];
}