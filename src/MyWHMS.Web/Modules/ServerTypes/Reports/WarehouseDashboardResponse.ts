import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseDashboardClassification } from "./WarehouseDashboardClassification";
import { WarehouseDashboardOrderLine } from "./WarehouseDashboardOrderLine";
import { WarehouseDashboardRow } from "./WarehouseDashboardRow";

export interface WarehouseDashboardResponse extends ServiceResponse {
    Currency?: string;
    DisplayDecimals?: number;
    Warehouses?: WarehouseDashboardRow[];
    PartnerClassifications?: WarehouseDashboardClassification[];
    RecentPurchaseLines?: WarehouseDashboardOrderLine[];
    RecentSalesLines?: WarehouseDashboardOrderLine[];
}
