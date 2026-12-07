import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { StockOperationStatusResponse } from "../Common/StockOperationStatusResponse";
import { StockAdjustmentDetails } from "./StockAdjustmentDetails";
import { StockAdjustmentOperationRequest } from "./StockAdjustmentOperationRequest";
import { StockAdjustmentRequest } from "./StockAdjustmentRequest";
import { StockAdjustmentResponse } from "./StockAdjustmentResponse";
import { StockAdjustmentRow } from "./StockAdjustmentRow";
import { StockAdjustmentSaveRequest } from "./StockAdjustmentSaveRequest";

export namespace StockAdjustmentService {
    export const baseUrl = 'Adjustments/StockAdjustment';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<StockAdjustmentRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<StockAdjustmentRow>>;
    export declare function Retrieve(request: StockAdjustmentRequest, onSuccess?: (response: StockAdjustmentDetails) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentDetails>;
    export declare function Create(request: StockAdjustmentSaveRequest, onSuccess?: (response: StockAdjustmentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentResponse>;
    export declare function Update(request: StockAdjustmentSaveRequest, onSuccess?: (response: StockAdjustmentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentResponse>;
    export declare function Confirm(request: StockAdjustmentRequest, onSuccess?: (response: StockAdjustmentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentResponse>;
    export declare function Cancel(request: StockAdjustmentRequest, onSuccess?: (response: StockAdjustmentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentResponse>;
    export declare function Post(request: StockAdjustmentOperationRequest, onSuccess?: (response: StockAdjustmentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentResponse>;
    export declare function Reverse(request: StockAdjustmentOperationRequest, onSuccess?: (response: StockAdjustmentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockAdjustmentResponse>;
    export declare function InspectPost(request: StockAdjustmentOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReverse(request: StockAdjustmentOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;

    export const Methods = {
        List: "Adjustments/StockAdjustment/List",
        Retrieve: "Adjustments/StockAdjustment/Retrieve",
        Create: "Adjustments/StockAdjustment/Create",
        Update: "Adjustments/StockAdjustment/Update",
        Confirm: "Adjustments/StockAdjustment/Confirm",
        Cancel: "Adjustments/StockAdjustment/Cancel",
        Post: "Adjustments/StockAdjustment/Post",
        Reverse: "Adjustments/StockAdjustment/Reverse",
        InspectPost: "Adjustments/StockAdjustment/InspectPost",
        InspectReverse: "Adjustments/StockAdjustment/InspectReverse"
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
        (<any>StockAdjustmentService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}