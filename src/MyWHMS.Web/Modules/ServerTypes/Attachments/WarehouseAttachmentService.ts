import { ServiceOptions, serviceRequest, ServiceResponse } from "@serenity-is/corelib";
import { WarehouseAttachmentIdRequest } from "./WarehouseAttachmentIdRequest";
import { WarehouseAttachmentList } from "./WarehouseAttachmentList";
import { WarehouseAttachmentOwnerList } from "./WarehouseAttachmentOwnerList";
import { WarehouseAttachmentOwnerLookupRequest } from "./WarehouseAttachmentOwnerLookupRequest";
import { WarehouseAttachmentOwnerRequest } from "./WarehouseAttachmentOwnerRequest";

export namespace WarehouseAttachmentService {
    export const baseUrl = 'Attachments/WarehouseAttachment';

    export declare function Owners(request: WarehouseAttachmentOwnerLookupRequest, onSuccess?: (response: WarehouseAttachmentOwnerList) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseAttachmentOwnerList>;
    export declare function List(request: WarehouseAttachmentOwnerRequest, onSuccess?: (response: WarehouseAttachmentList) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseAttachmentList>;
    export declare function Remove(request: WarehouseAttachmentIdRequest, onSuccess?: (response: ServiceResponse) => void, opt?: ServiceOptions<any>): PromiseLike<ServiceResponse>;

    export const Methods = {
        Owners: "Attachments/WarehouseAttachment/Owners",
        List: "Attachments/WarehouseAttachment/List",
        Remove: "Attachments/WarehouseAttachment/Remove"
    } as const;

    [
        'Owners',
        'List',
        'Remove'
    ].forEach(x => {
        (<any>WarehouseAttachmentService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}