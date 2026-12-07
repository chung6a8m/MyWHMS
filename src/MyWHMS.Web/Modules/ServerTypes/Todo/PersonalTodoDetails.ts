import { ServiceResponse } from "@serenity-is/corelib";
import { PersonalTodoItemData } from "./PersonalTodoItemData";

export interface PersonalTodoDetails extends ServiceResponse {
    Name?: string;
    Description?: string;
    Items?: PersonalTodoItemData[];
    Id?: string;
    Revision?: string;
}