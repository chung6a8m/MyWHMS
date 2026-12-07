import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { VendorCategoryRow } from "./VendorCategoryRow";

export namespace VendorCategoryService {
    export const baseUrl = 'MasterData/VendorCategory';

    export declare function Create(request: SaveRequest<VendorCategoryRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<VendorCategoryRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<VendorCategoryRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<VendorCategoryRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<VendorCategoryRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<VendorCategoryRow>>;

    export const Methods = {
        Create: "MasterData/VendorCategory/Create",
        Update: "MasterData/VendorCategory/Update",
        Delete: "MasterData/VendorCategory/Delete",
        Retrieve: "MasterData/VendorCategory/Retrieve",
        List: "MasterData/VendorCategory/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>VendorCategoryService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}