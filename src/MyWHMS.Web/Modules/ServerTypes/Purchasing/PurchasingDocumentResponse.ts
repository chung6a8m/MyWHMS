import { ServiceResponse } from "@serenity-is/corelib";

export interface PurchasingDocumentResponse extends ServiceResponse {
    Id?: string;
    Revision?: string;
    State?: number;
}