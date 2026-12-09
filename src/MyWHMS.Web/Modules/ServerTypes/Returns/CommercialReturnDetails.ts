import { ServiceResponse } from "@serenity-is/corelib";
import { CommercialReturnLineView } from "./CommercialReturnLineView";

export interface CommercialReturnDetails extends ServiceResponse {
    Id?: string;
    Number?: string;
    Kind?: string;
    SourceId?: string;
    SourceNumber?: string;
    WarehouseId?: number;
    WarehouseName?: string;
    DocumentDate?: string;
    State?: number;
    Revision?: string;
    Currency?: string;
    Lines?: CommercialReturnLineView[];
}