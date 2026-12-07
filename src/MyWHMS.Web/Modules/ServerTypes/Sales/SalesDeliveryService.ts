import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { SalesDeliveryCommandResponse } from "./SalesDeliveryCommandResponse";
import { SalesDeliveryDetails } from "./SalesDeliveryDetails";
import { SalesDeliveryOperationRequest } from "./SalesDeliveryOperationRequest";
import { SalesDeliveryRow } from "./SalesDeliveryRow";
import { SalesDeliverySaveRequest } from "./SalesDeliverySaveRequest";
import { SalesDocumentRequest } from "./SalesDocumentRequest";

export namespace SalesDeliveryService {
    export const baseUrl = 'Sales/SalesDelivery';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<SalesDeliveryRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<SalesDeliveryRow>>;
    export declare function Retrieve(request: SalesDocumentRequest, onSuccess?: (response: SalesDeliveryDetails) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryDetails>;
    export declare function Create(request: SalesDeliverySaveRequest, onSuccess?: (response: SalesDeliveryCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryCommandResponse>;
    export declare function Update(request: SalesDeliverySaveRequest, onSuccess?: (response: SalesDeliveryCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryCommandResponse>;
    export declare function Confirm(request: SalesDocumentRequest, onSuccess?: (response: SalesDeliveryCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryCommandResponse>;
    export declare function Cancel(request: SalesDocumentRequest, onSuccess?: (response: SalesDeliveryCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryCommandResponse>;
    export declare function Post(request: SalesDeliveryOperationRequest, onSuccess?: (response: SalesDeliveryCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryCommandResponse>;
    export declare function Reverse(request: SalesDeliveryOperationRequest, onSuccess?: (response: SalesDeliveryCommandResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SalesDeliveryCommandResponse>;

    export const Methods = {
        List: "Sales/SalesDelivery/List",
        Retrieve: "Sales/SalesDelivery/Retrieve",
        Create: "Sales/SalesDelivery/Create",
        Update: "Sales/SalesDelivery/Update",
        Confirm: "Sales/SalesDelivery/Confirm",
        Cancel: "Sales/SalesDelivery/Cancel",
        Post: "Sales/SalesDelivery/Post",
        Reverse: "Sales/SalesDelivery/Reverse"
    } as const;

    [
        'List',
        'Retrieve',
        'Create',
        'Update',
        'Confirm',
        'Cancel',
        'Post',
        'Reverse'
    ].forEach(x => {
        (<any>SalesDeliveryService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}