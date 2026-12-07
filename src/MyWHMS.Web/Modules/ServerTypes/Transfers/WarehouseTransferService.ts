import { ListRequest, ListResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { StockOperationStatusResponse } from "../Common/StockOperationStatusResponse";
import { WarehouseTransferDetails } from "./WarehouseTransferDetails";
import { WarehouseTransferOperationRequest } from "./WarehouseTransferOperationRequest";
import { WarehouseTransferRequest } from "./WarehouseTransferRequest";
import { WarehouseTransferResponse } from "./WarehouseTransferResponse";
import { WarehouseTransferRow } from "./WarehouseTransferRow";
import { WarehouseTransferSaveRequest } from "./WarehouseTransferSaveRequest";

export namespace WarehouseTransferService {
    export const baseUrl = 'Transfers/WarehouseTransfer';

    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<WarehouseTransferRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<WarehouseTransferRow>>;
    export declare function Retrieve(request: WarehouseTransferRequest, onSuccess?: (response: WarehouseTransferDetails) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferDetails>;
    export declare function Create(request: WarehouseTransferSaveRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function Update(request: WarehouseTransferSaveRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function Confirm(request: WarehouseTransferRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function Cancel(request: WarehouseTransferRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function Dispatch(request: WarehouseTransferOperationRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function Receive(request: WarehouseTransferOperationRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function ReverseReceipt(request: WarehouseTransferOperationRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function ReverseDispatch(request: WarehouseTransferOperationRequest, onSuccess?: (response: WarehouseTransferResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseTransferResponse>;
    export declare function InspectDispatch(request: WarehouseTransferOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReceive(request: WarehouseTransferOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReverseReceipt(request: WarehouseTransferOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;
    export declare function InspectReverseDispatch(request: WarehouseTransferOperationRequest, onSuccess?: (response: StockOperationStatusResponse) => void, opt?: ServiceOptions<any>): PromiseLike<StockOperationStatusResponse>;

    export const Methods = {
        List: "Transfers/WarehouseTransfer/List",
        Retrieve: "Transfers/WarehouseTransfer/Retrieve",
        Create: "Transfers/WarehouseTransfer/Create",
        Update: "Transfers/WarehouseTransfer/Update",
        Confirm: "Transfers/WarehouseTransfer/Confirm",
        Cancel: "Transfers/WarehouseTransfer/Cancel",
        Dispatch: "Transfers/WarehouseTransfer/Dispatch",
        Receive: "Transfers/WarehouseTransfer/Receive",
        ReverseReceipt: "Transfers/WarehouseTransfer/ReverseReceipt",
        ReverseDispatch: "Transfers/WarehouseTransfer/ReverseDispatch",
        InspectDispatch: "Transfers/WarehouseTransfer/InspectDispatch",
        InspectReceive: "Transfers/WarehouseTransfer/InspectReceive",
        InspectReverseReceipt: "Transfers/WarehouseTransfer/InspectReverseReceipt",
        InspectReverseDispatch: "Transfers/WarehouseTransfer/InspectReverseDispatch"
    } as const;

    [
        'List',
        'Retrieve',
        'Create',
        'Update',
        'Confirm',
        'Cancel',
        'Dispatch',
        'Receive',
        'ReverseReceipt',
        'ReverseDispatch',
        'InspectDispatch',
        'InspectReceive',
        'InspectReverseReceipt',
        'InspectReverseDispatch'
    ].forEach(x => {
        (<any>WarehouseTransferService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}