import { ServiceOptions, ServiceRequest, serviceRequest } from "@serenity-is/corelib";
import { WarehouseDashboardResponse } from "./WarehouseDashboardResponse";
import { WarehouseReportOptionsResponse } from "./WarehouseReportOptionsResponse";
import { WarehouseReportRequest } from "./WarehouseReportRequest";
import { WarehouseReportResponse } from "./WarehouseReportResponse";

export namespace WarehouseReportService {
    export const baseUrl = 'Reports/WarehouseReport';

    export declare function List(request: WarehouseReportRequest, onSuccess?: (response: WarehouseReportResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseReportResponse>;
    export declare function Options(request: ServiceRequest, onSuccess?: (response: WarehouseReportOptionsResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseReportOptionsResponse>;
    export declare function Dashboard(request: WarehouseReportRequest, onSuccess?: (response: WarehouseDashboardResponse) => void, opt?: ServiceOptions<any>): PromiseLike<WarehouseDashboardResponse>;

    export const Methods = {
        List: "Reports/WarehouseReport/List",
        Options: "Reports/WarehouseReport/Options",
        Dashboard: "Reports/WarehouseReport/Dashboard"
    } as const;

    [
        'List',
        'Options',
        'Dashboard'
    ].forEach(x => {
        (<any>WarehouseReportService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}