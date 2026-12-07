import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { ProductGroupRow } from "./ProductGroupRow";

export namespace ProductGroupService {
    export const baseUrl = 'MasterData/ProductGroup';

    export declare function Create(request: SaveRequest<ProductGroupRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<ProductGroupRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<ProductGroupRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<ProductGroupRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<ProductGroupRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<ProductGroupRow>>;

    export const Methods = {
        Create: "MasterData/ProductGroup/Create",
        Update: "MasterData/ProductGroup/Update",
        Delete: "MasterData/ProductGroup/Delete",
        Retrieve: "MasterData/ProductGroup/Retrieve",
        List: "MasterData/ProductGroup/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>ProductGroupService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}