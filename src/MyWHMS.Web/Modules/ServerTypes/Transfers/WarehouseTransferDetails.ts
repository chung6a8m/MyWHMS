import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseTransferLineView } from "./WarehouseTransferLineView";
import { WarehouseTransferRow } from "./WarehouseTransferRow";

export interface WarehouseTransferDetails extends ServiceResponse {
    Entity?: WarehouseTransferRow;
    Lines?: WarehouseTransferLineView[];
}