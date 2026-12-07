import { ServiceResponse } from "@serenity-is/corelib";

export interface CommercialReturnResponse extends ServiceResponse {
    Id?: string;
    Revision?: string;
    State?: number;
    OperationId?: string;
    Replayed?: boolean;
}