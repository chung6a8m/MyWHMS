import { ServiceResponse } from "@serenity-is/corelib";
import { WarehouseAttachmentView } from "./WarehouseAttachmentView";

export interface WarehouseAttachmentList extends ServiceResponse {
    OwnerNumber?: string;
    WarehouseIds?: number[];
    Files?: WarehouseAttachmentView[];
}