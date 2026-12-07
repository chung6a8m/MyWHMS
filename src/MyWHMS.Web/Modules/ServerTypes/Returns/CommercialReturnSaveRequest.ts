import { ServiceRequest } from "@serenity-is/corelib";
import { CommercialReturnLineRequest } from "./CommercialReturnLineRequest";

export interface CommercialReturnSaveRequest extends ServiceRequest {
    Kind?: string;
    SourceId?: string;
    DocumentDate?: string;
    Lines?: CommercialReturnLineRequest[];
    Id?: string;
    Revision?: string;
}