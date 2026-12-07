import { ServiceResponse } from "@serenity-is/corelib";
import { SalesOrderLineView } from "./SalesOrderLineView";
import { SalesOrderRow } from "./SalesOrderRow";

export interface SalesOrderDetails extends ServiceResponse {
    Entity?: SalesOrderRow;
    Lines?: SalesOrderLineView[];
    HasOpenDeliveries?: boolean;
}