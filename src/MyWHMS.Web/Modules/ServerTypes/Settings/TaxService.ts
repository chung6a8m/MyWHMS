import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { TaxRow } from "./TaxRow";

export namespace TaxService {
    export const baseUrl = 'Settings/Tax';

    export declare function Create(request: SaveRequest<TaxRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<TaxRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<TaxRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<TaxRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<TaxRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<TaxRow>>;

    export const Methods = {
        Create: "Settings/Tax/Create",
        Update: "Settings/Tax/Update",
        Delete: "Settings/Tax/Delete",
        Retrieve: "Settings/Tax/Retrieve",
        List: "Settings/Tax/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>TaxService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}