import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { StockOperationStatusResponse } from "../Common/StockOperationStatusResponse";
import { StockCountDetails } from "./StockCountDetails";
import { StockCountOperationRequest } from "./StockCountOperationRequest";
import { StockCountRequest } from "./StockCountRequest";
import { StockCountResponse } from "./StockCountResponse";
import { StockCountRow } from "./StockCountRow";
import { StockCountSaveRequest } from "./StockCountSaveRequest";

export namespace StockCountService {
    export const baseUrl = 'StockCounts/StockCount';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<StockCountRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<StockCountRow>>;
    export declare function Retrieve(request: StockCountRequest, onSuccess?: (response: StockCountDetails) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountDetails>;
    export declare function Create(request: StockCountSaveRequest, onSuccess?: (response: StockCountResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountResponse>;
    export declare function Update(request: StockCountSaveRequest, onSuccess?: (response: StockCountResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountResponse>;
    export declare function Confirm(request: StockCountRequest, onSuccess?: (response: StockCountResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountResponse>;
    export declare function Cancel(request: StockCountRequest, onSuccess?: (response: StockCountResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountResponse>;
    export declare function Post(request: StockCountOperationRequest, onSuccess?: (response: StockCountResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountResponse>;
    export declare function Reverse(request: StockCountOperationRequest, onSuccess?: (response: StockCountResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockCountResponse>;
    export declare function InspectPost(request: StockCountOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReverse(request: StockCountOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;

    export const Methods = {
        List: "StockCounts/StockCount/List",
        Retrieve: "StockCounts/StockCount/Retrieve",
        Create: "StockCounts/StockCount/Create",
        Update: "StockCounts/StockCount/Update",
        Confirm: "StockCounts/StockCount/Confirm",
        Cancel: "StockCounts/StockCount/Cancel",
        Post: "StockCounts/StockCount/Post",
        Reverse: "StockCounts/StockCount/Reverse",
        InspectPost: "StockCounts/StockCount/InspectPost",
        InspectReverse: "StockCounts/StockCount/InspectReverse"
    } as const;

    [
        'List',
        'Retrieve',
        'Create',
        'Update',
        'Confirm',
        'Cancel',
        'Post',
        'Reverse',
        'InspectPost',
        'InspectReverse'
    ].forEach(x => {
        (<any>StockCountService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}