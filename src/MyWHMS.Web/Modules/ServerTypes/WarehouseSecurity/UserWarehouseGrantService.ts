import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { UserWarehouseGrantRow } from "./UserWarehouseGrantRow";

export namespace UserWarehouseGrantService {
    export const baseUrl = 'WarehouseSecurity/UserWarehouseGrant';

    export declare function Create(request: SaveRequest<UserWarehouseGrantRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<UserWarehouseGrantRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<UserWarehouseGrantRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<UserWarehouseGrantRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<UserWarehouseGrantRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<UserWarehouseGrantRow>>;

    export const Methods = {
        Create: "WarehouseSecurity/UserWarehouseGrant/Create",
        Update: "WarehouseSecurity/UserWarehouseGrant/Update",
        Delete: "WarehouseSecurity/UserWarehouseGrant/Delete",
        Retrieve: "WarehouseSecurity/UserWarehouseGrant/Retrieve",
        List: "WarehouseSecurity/UserWarehouseGrant/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>UserWarehouseGrantService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}