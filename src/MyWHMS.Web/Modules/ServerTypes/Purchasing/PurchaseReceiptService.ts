import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { StockOperationStatusResponse } from "../Common/StockOperationStatusResponse";
import { PurchaseReceiptCommandResponse } from "./PurchaseReceiptCommandResponse";
import { PurchaseReceiptDetails } from "./PurchaseReceiptDetails";
import { PurchaseReceiptOperationRequest } from "./PurchaseReceiptOperationRequest";
import { PurchaseReceiptRow } from "./PurchaseReceiptRow";
import { PurchaseReceiptSaveRequest } from "./PurchaseReceiptSaveRequest";
import { PurchasingDocumentRequest } from "./PurchasingDocumentRequest";

export namespace PurchaseReceiptService {
    export const baseUrl = 'Purchasing/PurchaseReceipt';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<PurchaseReceiptRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<PurchaseReceiptRow>>;
    export declare function Retrieve(request: PurchasingDocumentRequest, onSuccess?: (response: PurchaseReceiptDetails) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptDetails>;
    export declare function Create(request: PurchaseReceiptSaveRequest, onSuccess?: (response: PurchaseReceiptCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptCommandResponse>;
    export declare function Update(request: PurchaseReceiptSaveRequest, onSuccess?: (response: PurchaseReceiptCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptCommandResponse>;
    export declare function Confirm(request: PurchasingDocumentRequest, onSuccess?: (response: PurchaseReceiptCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptCommandResponse>;
    export declare function Cancel(request: PurchasingDocumentRequest, onSuccess?: (response: PurchaseReceiptCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptCommandResponse>;
    export declare function Post(request: PurchaseReceiptOperationRequest, onSuccess?: (response: PurchaseReceiptCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptCommandResponse>;
    export declare function Reverse(request: PurchaseReceiptOperationRequest, onSuccess?: (response: PurchaseReceiptCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseReceiptCommandResponse>;
    export declare function InspectPost(request: PurchaseReceiptOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReverse(request: PurchaseReceiptOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;

    export const Methods = {
        List: "Purchasing/PurchaseReceipt/List",
        Retrieve: "Purchasing/PurchaseReceipt/Retrieve",
        Create: "Purchasing/PurchaseReceipt/Create",
        Update: "Purchasing/PurchaseReceipt/Update",
        Confirm: "Purchasing/PurchaseReceipt/Confirm",
        Cancel: "Purchasing/PurchaseReceipt/Cancel",
        Post: "Purchasing/PurchaseReceipt/Post",
        Reverse: "Purchasing/PurchaseReceipt/Reverse",
        InspectPost: "Purchasing/PurchaseReceipt/InspectPost",
        InspectReverse: "Purchasing/PurchaseReceipt/InspectReverse"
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
        (<any>PurchaseReceiptService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}