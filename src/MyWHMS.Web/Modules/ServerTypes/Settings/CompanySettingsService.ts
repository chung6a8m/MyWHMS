import { ListRequest, ListResponse, RetrieveRequest, RetrieveResponse, SaveRequest, SaveResponse, ServiceOptions, serviceRequest } from "@serenity-is/corelib";
import { CompanySettingsRow } from "./CompanySettingsRow";

export namespace CompanySettingsService {
    export const baseUrl = 'Settings/CompanySettings';

    export declare function Update(request: SaveRequest<CompanySettingsRow>, onSuccess?: (response: SaveResponse) => void, opt?: ServiceOptions<any>): PromiseLike<SaveResponse>;
    export declare function Retrieve(request: RetrieveRequest, onSuccess?: (response: RetrieveResponse<CompanySettingsRow>) => void, opt?: ServiceOptions<any>): PromiseLike<RetrieveResponse<CompanySettingsRow>>;
    export declare function List(request: ListRequest, onSuccess?: (response: ListResponse<CompanySettingsRow>) => void, opt?: ServiceOptions<any>): PromiseLike<ListResponse<CompanySettingsRow>>;

    export const Methods = {
        Update: "Settings/CompanySettings/Update",
        Retrieve: "Settings/CompanySettings/Retrieve",
        List: "Settings/CompanySettings/List"
    } as const;

    [
        'Update',
        'Retrieve',
        'List'
    ].forEach(x => {
        (<any>CompanySettingsService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}