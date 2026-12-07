import { ServiceResponse } from "@serenity-is/corelib";

export interface PersonalTodoResponse extends ServiceResponse {
    Id?: string;
    Revision?: string;
}