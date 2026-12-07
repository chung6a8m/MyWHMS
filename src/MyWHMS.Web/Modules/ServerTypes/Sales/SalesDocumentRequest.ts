import { ServiceRequest } from "@serenity-is/corelib";

export interface SalesDocumentRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}