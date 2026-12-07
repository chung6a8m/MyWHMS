import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { StockOperationStatusResponse } from "../Common/StockOperationStatusResponse";
import { CommercialReturnDetails } from "./CommercialReturnDetails";
import { CommercialReturnOperationRequest } from "./CommercialReturnOperationRequest";
import { CommercialReturnRequest } from "./CommercialReturnRequest";
import { CommercialReturnResponse } from "./CommercialReturnResponse";
import { CommercialReturnRow } from "./CommercialReturnRow";
import { CommercialReturnSaveRequest } from "./CommercialReturnSaveRequest";
import { CommercialReturnSourceLineView } from "./CommercialReturnSourceLineView";
import { CommercialReturnSourceListRequest } from "./CommercialReturnSourceListRequest";
import { CommercialReturnSourceRequest } from "./CommercialReturnSourceRequest";
import { CommercialReturnSourceView } from "./CommercialReturnSourceView";

export namespace CommercialReturnService {
    export const baseUrl = 'Returns/CommercialReturn';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<CommercialReturnRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<CommercialReturnRow>>;
    export declare function Retrieve(request: CommercialReturnRequest, onSuccess?: (response: CommercialReturnDetails) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnDetails>;
    export declare function SourceList(request: CommercialReturnSourceListRequest, onSuccess?: (response: ListResponse<CommercialReturnSourceView>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<CommercialReturnSourceView>>;
    export declare function SourceLines(request: CommercialReturnSourceRequest, onSuccess?: (response: ListResponse<CommercialReturnSourceLineView>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<CommercialReturnSourceLineView>>;
    export declare function Create(request: CommercialReturnSaveRequest, onSuccess?: (response: CommercialReturnResponse) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnResponse>;
    export declare function Update(request: CommercialReturnSaveRequest, onSuccess?: (response: CommercialReturnResponse) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnResponse>;
    export declare function Confirm(request: CommercialReturnRequest, onSuccess?: (response: CommercialReturnResponse) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnResponse>;
    export declare function Cancel(request: CommercialReturnRequest, onSuccess?: (response: CommercialReturnResponse) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnResponse>;
    export declare function Post(request: CommercialReturnOperationRequest, onSuccess?: (response: CommercialReturnResponse) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnResponse>;
    export declare function Reverse(request: CommercialReturnOperationRequest, onSuccess?: (response: CommercialReturnResponse) => void, opt?: ServiceOptions<any>): PromiseLike<CommercialReturnResponse>;
    export declare function InspectPost(request: CommercialReturnOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReverse(request: CommercialReturnOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;

    export const Methods = {
        List: "Returns/CommercialReturn/List",
        Retrieve: "Returns/CommercialReturn/Retrieve",
        SourceList: "Returns/CommercialReturn/SourceList",
        SourceLines: "Returns/CommercialReturn/SourceLines",
        Create: "Returns/CommercialReturn/Create",
        Update: "Returns/CommercialReturn/Update",
        Confirm: "Returns/CommercialReturn/Confirm",
        Cancel: "Returns/CommercialReturn/Cancel",
        Post: "Returns/CommercialReturn/Post",
        Reverse: "Returns/CommercialReturn/Reverse",
        InspectPost: "Returns/CommercialReturn/InspectPost",
        InspectReverse: "Returns/CommercialReturn/InspectReverse"
    } as const;

    [
        'List',
        'Retrieve',
        'SourceList',
        'SourceLines',
        'Create',
        'Update',
        'Confirm',
        'Cancel',
        'Post',
        'Reverse',
        'InspectPost',
        'InspectReverse'
    ].forEach(x => {
        (<any>CommercialReturnService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}