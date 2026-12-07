import { ServiceResponse } from "@serenity-is/corelib";

export interface SalesDocumentResponse extends ServiceResponse {
    Id?: string;
    Revision?: string;
    State?: number;
}