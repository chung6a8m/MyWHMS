import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseAttachmentOwner } from "./WarehouseAttachmentOwner";

export interface WarehouseAttachmentOwnerList extends ServiceResponse {
    Owners?: WarehouseAttachmentOwner[];
    HasMore?: boolean;
}