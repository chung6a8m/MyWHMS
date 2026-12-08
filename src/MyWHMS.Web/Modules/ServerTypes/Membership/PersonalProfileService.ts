import { ServiceOptions, ServiceRequest, serviceRequest } from "@serenity-is/corelib";
import { PersonalProfileDetails } from "./PersonalProfileDetails";
import { PersonalProfileUpdateRequest } from "./PersonalProfileUpdateRequest";

export namespace PersonalProfileService {
    export const baseUrl = 'Membership/PersonalProfile';

    export declare function Retrieve(request: ServiceRequest, onSuccess?: (response: PersonalProfileDetails) => void, opt?: ServiceOptions<any>): PromiseLike<PersonalProfileDetails>;
    export declare function Update(request: PersonalProfileUpdateRequest, onSuccess?: (response: PersonalProfileDetails) => void, opt?: ServiceOptions<any>): PromiseLike<PersonalProfileDetails>;

    export const Methods = {
        Retrieve: "Membership/PersonalProfile/Retrieve",
        Update: "Membership/PersonalProfile/Update"
    } as const;

    [
        'Retrieve',
        'Update'
    ].forEach(x => {
        (<any>PersonalProfileService)[x] = function (r, s, o) {
            return serviceRequest(baseUrl + '/' + x, r, s, o);
        };
    });
}