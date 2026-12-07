import { DeleteResponse, ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { PersonalTodoDetails } from "./PersonalTodoDetails";
import { PersonalTodoRequest } from "./PersonalTodoRequest";
import { PersonalTodoResponse } from "./PersonalTodoResponse";
import { PersonalTodoSaveRequest } from "./PersonalTodoSaveRequest";
import { PersonalTodoSummary } from "./PersonalTodoSummary";

export namespace PersonalTodoService {
    export const baseUrl = 'Todo/PersonalTodo';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<PersonalTodoSummary>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<PersonalTodoSummary>>;
    export declare function Retrieve(request: PersonalTodoRequest, onSuccess?: (response: PersonalTodoDetails) => void, opt?: ServiceOptions<any>): PromiseLike<PersonalTodoDetails>;
    export declare function Create(request: PersonalTodoSaveRequest, onSuccess?: (response: PersonalTodoResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PersonalTodoResponse>;
    export declare function Update(request: PersonalTodoSaveRequest, onSuccess?: (response: PersonalTodoResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PersonalTodoResponse>;
    export declare function Delete(request: PersonalTodoRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;

    export const Methods = {
        List: "Todo/PersonalTodo/List",
        Retrieve: "Todo/PersonalTodo/Retrieve",
        Create: "Todo/PersonalTodo/Create",
        Update: "Todo/PersonalTodo/Update",
        Delete: "Todo/PersonalTodo/Delete"
    } as const;

    [
        'List',
        'Retrieve',
        'Create',
        'Update',
        'Delete'
    ].forEach(x => {
        (<any>PersonalTodoService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}