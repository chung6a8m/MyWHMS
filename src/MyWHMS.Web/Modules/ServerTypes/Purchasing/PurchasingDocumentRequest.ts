import { ServiceRequest } from "@serenity-is/corelib";

export interface PurchasingDocumentRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}