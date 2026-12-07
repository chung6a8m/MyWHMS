import { ServiceResponse } from "@serenity-is/corelib";
import { SalesDeliveryLineView } from "./SalesDeliveryLineView";
import { SalesDeliveryRow } from "./SalesDeliveryRow";

export interface SalesDeliveryDetails extends ServiceResponse {
    Entity?: SalesDeliveryRow;
    Lines?: SalesDeliveryLineView[];
    OrderOpen?: boolean;
}