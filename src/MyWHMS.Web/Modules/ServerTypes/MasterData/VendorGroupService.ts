import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { VendorGroupRow } from "./VendorGroupRow";

export namespace VendorGroupService {
    export const baseUrl = 'MasterData/VendorGroup';

    export declare function Create(request: SaveRequest<VendorGroupRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<VendorGroupRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<VendorGroupRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<VendorGroupRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<VendorGroupRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<VendorGroupRow>>;

    export const Methods = {
        Create: "MasterData/VendorGroup/Create",
        Update: "MasterData/VendorGroup/Update",
        Delete: "MasterData/VendorGroup/Delete",
        Retrieve: "MasterData/VendorGroup/Retrieve",
        List: "MasterData/VendorGroup/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>VendorGroupService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}