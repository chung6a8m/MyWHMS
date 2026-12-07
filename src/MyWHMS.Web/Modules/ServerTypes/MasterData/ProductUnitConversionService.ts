import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { ProductUnitConversionRow } from "./ProductUnitConversionRow";

export namespace ProductUnitConversionService {
    export const baseUrl = 'MasterData/ProductUnitConversion';

    export declare function Create(request: SaveRequest<ProductUnitConversionRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<ProductUnitConversionRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<ProductUnitConversionRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<ProductUnitConversionRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<ProductUnitConversionRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<ProductUnitConversionRow>>;

    export const Methods = {
        Create: "MasterData/ProductUnitConversion/Create",
        Update: "MasterData/ProductUnitConversion/Update",
        Delete: "MasterData/ProductUnitConversion/Delete",
        Retrieve: "MasterData/ProductUnitConversion/Retrieve",
        List: "MasterData/ProductUnitConversion/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>ProductUnitConversionService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}