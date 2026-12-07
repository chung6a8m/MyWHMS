import { ServiceRequest } from "@serenity-is/corelib";

export interface PersonalTodoRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
}