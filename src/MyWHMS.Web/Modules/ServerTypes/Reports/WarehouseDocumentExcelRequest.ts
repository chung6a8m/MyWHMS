import { ServiceRequest } from "@serenity-is/corelib";

export interface WarehouseDocumentExcelRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}