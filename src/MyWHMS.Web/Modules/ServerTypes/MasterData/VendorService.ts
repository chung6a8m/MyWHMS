import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { VendorRow } from "./VendorRow";

export namespace VendorService {
    export const baseUrl = 'MasterData/Vendor';

    export declare function Create(request: SaveRequest<VendorRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<VendorRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<VendorRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<VendorRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<VendorRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<VendorRow>>;

    export const Methods = {
        Create: "MasterData/Vendor/Create",
        Update: "MasterData/Vendor/Update",
        Delete: "MasterData/Vendor/Delete",
        Retrieve: "MasterData/Vendor/Retrieve",
        List: "MasterData/Vendor/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>VendorService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}