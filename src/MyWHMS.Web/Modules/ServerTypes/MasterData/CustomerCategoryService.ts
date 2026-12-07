import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { CustomerCategoryRow } from "./CustomerCategoryRow";

export namespace CustomerCategoryService {
    export const baseUrl = 'MasterData/CustomerCategory';

    export declare function Create(request: SaveRequest<CustomerCategoryRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<CustomerCategoryRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<CustomerCategoryRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<CustomerCategoryRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<CustomerCategoryRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<CustomerCategoryRow>>;

    export const Methods = {
        Create: "MasterData/CustomerCategory/Create",
        Update: "MasterData/CustomerCategory/Update",
        Delete: "MasterData/CustomerCategory/Delete",
        Retrieve: "MasterData/CustomerCategory/Retrieve",
        List: "MasterData/CustomerCategory/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>CustomerCategoryService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}