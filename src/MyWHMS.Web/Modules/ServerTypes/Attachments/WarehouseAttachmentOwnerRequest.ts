import { ServiceRequest } from "@serenity-is/corelib";

export interface WarehouseAttachmentOwnerRequest extends ServiceRequest {
    OwnerKind?: string;
    OwnerId?: string;
}