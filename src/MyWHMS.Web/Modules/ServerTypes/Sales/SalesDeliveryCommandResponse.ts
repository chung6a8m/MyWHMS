import { ServiceResponse } from "@serenity-is/corelib";

export interface SalesDeliveryCommandResponse extends ServiceResponse {
    OperationId?: string;
    Replayed?: boolean;
    Id?: string;
    Revision?: string;
    State?: number;
}