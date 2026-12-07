import { ServiceRequest } from "@serenity-is/corelib";

export interface WarehouseAttachmentOwnerLookupRequest extends ServiceRequest {
    OwnerKind?: string;
    ContainsText?: string;
    Skip?: number;
    Take?: number;
}