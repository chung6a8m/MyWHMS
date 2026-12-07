import { ServiceRequest } from "@serenity-is/corelib";
import { PersonalTodoItemData } from "./PersonalTodoItemData";

export interface PersonalTodoSaveRequest extends ServiceRequest {
    Id?: string;
    Revision?: string;
    Name?: string;
    Description?: string;
    Items?: PersonalTodoItemData[];
}