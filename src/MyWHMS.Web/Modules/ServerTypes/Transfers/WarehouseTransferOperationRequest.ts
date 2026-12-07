import { ServiceRequest } from "@serenity-is/corelib";

export interface WarehouseTransferOperationRequest extends ServiceRequest {
    OperationId?: string;
    Reason?: string;
    ReceiptDate?: string;
    Id?: string;
    Revision?: string;
}