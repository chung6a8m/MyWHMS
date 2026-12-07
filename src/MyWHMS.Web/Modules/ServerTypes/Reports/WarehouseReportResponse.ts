import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseReportColumn } from "./WarehouseReportColumn";
import { WarehouseReportRow } from "./WarehouseReportRow";

export interface WarehouseReportResponse extends ServiceResponse {
    Columns?: WarehouseReportColumn[];
    Rows?: WarehouseReportRow[];
    HasMore?: boolean;
    Currency?: string;
    DisplayDecimals?: number;
}