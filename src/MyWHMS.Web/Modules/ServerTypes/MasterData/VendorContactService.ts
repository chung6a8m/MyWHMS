import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { VendorContactRow } from "./VendorContactRow";

export namespace VendorContactService {
    export const baseUrl = 'MasterData/VendorContact';

    export declare function Create(request: SaveRequest<VendorContactRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<VendorContactRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<VendorContactRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<VendorContactRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<VendorContactRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<VendorContactRow>>;

    export const Methods = {
        Create: "MasterData/VendorContact/Create",
        Update: "MasterData/VendorContact/Update",
        Delete: "MasterData/VendorContact/Delete",
        Retrieve: "MasterData/VendorContact/Retrieve",
        List: "MasterData/VendorContact/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>VendorContactService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}