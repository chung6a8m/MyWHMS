import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { PurchaseOrderDetails } from "./PurchaseOrderDetails";
import { PurchaseOrderRow } from "./PurchaseOrderRow";
import { PurchaseOrderSaveRequest } from "./PurchaseOrderSaveRequest";
import { PurchasingDocumentRequest } from "./PurchasingDocumentRequest";
import { PurchasingDocumentResponse } from "./PurchasingDocumentResponse";

export namespace PurchaseOrderService {
    export const baseUrl = 'Purchasing/PurchaseOrder';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<PurchaseOrderRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<PurchaseOrderRow>>;
    export declare function Retrieve(request: PurchasingDocumentRequest, onSuccess?: (response: PurchaseOrderDetails) => void, opt?: ServiceOptions<any>): PromiseLike<PurchaseOrderDetails>;
    export declare function Create(request: PurchaseOrderSaveRequest, onSuccess?: (response: PurchasingDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchasingDocumentResponse>;
    export declare function Update(request: PurchaseOrderSaveRequest, onSuccess?: (response: PurchasingDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchasingDocumentResponse>;
    export declare function Confirm(request: PurchasingDocumentRequest, onSuccess?: (response: PurchasingDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchasingDocumentResponse>;
    export declare function Cancel(request: PurchasingDocumentRequest, onSuccess?: (response: PurchasingDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchasingDocumentResponse>;
    export declare function Close(request: PurchasingDocumentRequest, onSuccess?: (response: PurchasingDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<PurchasingDocumentResponse>;

    export const Methods = {
        List: "Purchasing/PurchaseOrder/List",
        Retrieve: "Purchasing/PurchaseOrder/Retrieve",
        Create: "Purchasing/PurchaseOrder/Create",
        Update: "Purchasing/PurchaseOrder/Update",
        Confirm: "Purchasing/PurchaseOrder/Confirm",
        Cancel: "Purchasing/PurchaseOrder/Cancel",
        Close: "Purchasing/PurchaseOrder/Close"
    } as const;

    [
        'List',
        'Retrieve',
        'Create',
        'Update',
        'Confirm',
        'Cancel',
        'Close'
    ].forEach(x => {
        (<any>PurchaseOrderService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}