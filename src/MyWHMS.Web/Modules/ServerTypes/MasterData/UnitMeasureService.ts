import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { UnitMeasureRow } from "./UnitMeasureRow";

export namespace UnitMeasureService {
    export const baseUrl = 'MasterData/UnitMeasure';

    export declare function Create(request: SaveRequest<UnitMeasureRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<UnitMeasureRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<UnitMeasureRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<UnitMeasureRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<UnitMeasureRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<UnitMeasureRow>>;

    export const Methods = {
        Create: "MasterData/UnitMeasure/Create",
        Update: "MasterData/UnitMeasure/Update",
        Delete: "MasterData/UnitMeasure/Delete",
        Retrieve: "MasterData/UnitMeasure/Retrieve",
        List: "MasterData/UnitMeasure/List"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>UnitMeasureService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}