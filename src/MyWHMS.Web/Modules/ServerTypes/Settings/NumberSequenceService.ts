import { ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { NumberSequenceRow } from "./NumberSequenceRow";

export namespace NumberSequenceService {
    export const baseUrl = 'Settings/NumberSequence';

    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<NumberSequenceRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<NumberSequenceRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<NumberSequenceRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<NumberSequenceRow>>;

    export const Methods = {
        Retrieve: "Settings/NumberSequence/Retrieve",
        List: "Settings/NumberSequence/List"
    } as const;

    [
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>NumberSequenceService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}