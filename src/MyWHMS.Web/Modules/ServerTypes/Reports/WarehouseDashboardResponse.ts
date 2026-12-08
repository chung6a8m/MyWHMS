import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseDashboardClassification } from "./WarehouseDashboardClassification";
import { WarehouseDashboardRow } from "./WarehouseDashboardRow";

export interface WarehouseDashboardResponse extends ServiceResponse {
    Currency?: string;
    DisplayDecimals?: number;
    Warehouses?: WarehouseDashboardRow[];
    PartnerClassifications?: WarehouseDashboardClassification[];
}
