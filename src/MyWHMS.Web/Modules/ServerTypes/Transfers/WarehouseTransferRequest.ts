import { ServiceRequest } from "@serenity-is/corelib";

export interface WarehouseTransferRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}