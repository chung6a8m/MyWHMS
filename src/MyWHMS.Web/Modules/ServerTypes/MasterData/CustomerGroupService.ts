import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { CustomerGroupRow } from "./CustomerGroupRow";

export namespace CustomerGroupService {
    export const baseUrl = 'MasterData/CustomerGroup';

    export declare function Create(request: SaveRequest<CustomerGroupRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<CustomerGroupRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<CustomerGroupRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<CustomerGroupRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<CustomerGroupRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<CustomerGroupRow>>;

    export const Methods = {
        Create: "MasterData/CustomerGroup/Create",
        Update: "MasterData/CustomerGroup/Update",
        Delete: "MasterData/CustomerGroup/Delete",
        Retrieve: "MasterData/CustomerGroup/Retrieve",
        List: "MasterData/CustomerGroup/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>CustomerGroupService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}