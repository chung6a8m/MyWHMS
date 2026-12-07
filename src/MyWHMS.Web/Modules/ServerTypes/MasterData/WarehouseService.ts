import { DeleteRequest, DeleteResponse, ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, ServiceRequest, serviceRequest } from "@serenity-is/corelib";
import { WarehouseRow } from "./WarehouseRow";
import { WarehouseSummaryResponse } from "./WarehouseSummaryResponse";

export namespace WarehouseService {
    export const baseUrl = 'MasterData/Warehouse';

    export declare function Create(request: SaveRequest<WarehouseRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Update(request: SaveRequest<WarehouseRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Delete(request: DeleteRequest, onSuccess?: (response: DeleteResponse) => void, opt?: ServiceOptions<any>): PromiseLike<DeleteResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<WarehouseRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<WarehouseRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<WarehouseRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<WarehouseRow>>;
    export declare function Summary(request: ServiceRequest, onSuccess?: (response: WarehouseSummaryResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseSummaryResponse>;

    export const Methods = {
        Create: "MasterData/Warehouse/Create",
        Update: "MasterData/Warehouse/Update",
        Delete: "MasterData/Warehouse/Delete",
        Retrieve: "MasterData/Warehouse/Retrieve",
        List: "MasterData/Warehouse/List",
        Summary: "MasterData/Warehouse/Summary"
    } as const;

    [
        'Create',
        'Update',
        'Delete',
        'Retrieve',
        'List',
        'Summary'
    ].forEach(x => {
        (<any>WarehouseService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}