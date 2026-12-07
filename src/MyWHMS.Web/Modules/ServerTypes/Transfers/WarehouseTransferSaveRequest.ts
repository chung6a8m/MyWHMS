import { ServiceRequest } from "@serenity-is/corelib";
import { WarehouseTransferLineRequest } from "./WarehouseTransferLineRequest";

export interface WarehouseTransferSaveRequest extends ServiceRequest {
    SourceWarehouseId?: number;
    DestinationWarehouseId?: number;
    DocumentDate?: string;
    Lines?: WarehouseTransferLineRequest[];
    Id?: string;
    Revision?: string;
}