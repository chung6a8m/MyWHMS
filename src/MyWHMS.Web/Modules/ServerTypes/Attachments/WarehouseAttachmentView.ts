import { ServiceResponse } from "@serenity-is/corelib";

export interface WarehouseAttachmentView extends ServiceResponse {
    Id?: string;
    Name?: string;
    MediaType?: string;
    Size?: number;
    UploadedUtc?: string;
}