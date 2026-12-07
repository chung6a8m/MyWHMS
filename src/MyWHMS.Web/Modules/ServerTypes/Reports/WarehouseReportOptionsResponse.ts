import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseReportWarehouse } from "./WarehouseReportWarehouse";

export interface WarehouseReportOptionsResponse extends ServiceResponse {
    Warehouses?: WarehouseReportWarehouse[];
}