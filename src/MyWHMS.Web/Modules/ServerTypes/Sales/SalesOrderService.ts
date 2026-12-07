import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { SalesDocumentRequest } from "./SalesDocumentRequest";
import { SalesDocumentResponse } from "./SalesDocumentResponse";
import { SalesOrderDetails } from "./SalesOrderDetails";
import { SalesOrderRow } from "./SalesOrderRow";
import { SalesOrderSaveRequest } from "./SalesOrderSaveRequest";

export namespace SalesOrderService {
    export const baseUrl = 'Sales/SalesOrder';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<SalesOrderRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<SalesOrderRow>>;
    export declare function Retrieve(request: SalesDocumentRequest, onSuccess?: (response: SalesOrderDetails) => void, opt?: ServiceOptions<any>): PromiseLike<SalesOrderDetails>;
    export declare function Create(request: SalesOrderSaveRequest, onSuccess?: (response: SalesDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDocumentResponse>;
    export declare function Update(request: SalesOrderSaveRequest, onSuccess?: (response: SalesDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDocumentResponse>;
    export declare function Confirm(request: SalesDocumentRequest, onSuccess?: (response: SalesDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDocumentResponse>;
    export declare function Cancel(request: SalesDocumentRequest, onSuccess?: (response: SalesDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDocumentResponse>;
    export declare function Close(request: SalesDocumentRequest, onSuccess?: (response: SalesDocumentResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDocumentResponse>;

    export const Methods = {
        List: "Sales/SalesOrder/List",
        Retrieve: "Sales/SalesOrder/Retrieve",
        Create: "Sales/SalesOrder/Create",
        Update: "Sales/SalesOrder/Update",
        Confirm: "Sales/SalesOrder/Confirm",
        Cancel: "Sales/SalesOrder/Cancel",
        Close: "Sales/SalesOrder/Close"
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
        (<any>SalesOrderService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}