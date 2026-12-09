import { getCookie, postToService, resolveUrl, ServiceResponse } from "@serenity-is/corelib";
import { guardSessionNavigation, sessionBoundUrl } from "../../Common/Authentication/SessionManager";
import { PersonalProfileDetails, PersonalProfileService as service, PersonalProfileTexts as text } from "../../ServerTypes/Membership";

const options = { blockUI: false, errorMode: "none" } as const;
const endpoint = "~/Services/" + service.baseUrl + "/";

export default async function personalProfilePage() {
    const root = document.querySelector<HTMLElement>("#PersonalProfile");
    if (!root) return;
    const fields = root.querySelector<HTMLFormElement>("#PersonalProfileFields");
    const controls = root.querySelector<HTMLFieldSetElement>("#PersonalProfileControls");
    const firstName = root.querySelector<HTMLInputElement>("#PersonalProfileFirstName");
    const lastName = root.querySelector<HTMLInputElement>("#PersonalProfileLastName");
    const companyLabel = root.querySelector<HTMLInputElement>("#PersonalProfileCompanyLabel");
    const avatarForm = root.querySelector<HTMLFormElement>("#PersonalProfileAvatarForm");
    const avatarControls = root.querySelector<HTMLFieldSetElement>("#PersonalProfileAvatarControls");
    const image = root.querySelector<HTMLImageElement>("#PersonalProfileAvatar");
    const fileInput = root.querySelector<HTMLInputElement>("#PersonalProfileAvatarFile");
    const status = root.querySelector<HTMLElement>("#PersonalProfileStatus");

    function showFields(profile: PersonalProfileDetails) {
        firstName.value = profile.FirstName ?? "";
        lastName.value = profile.LastName ?? "";
        companyLabel.value = profile.CompanyLabel ?? "";
    }

    function showAvatar() {
        image.src = sessionBoundUrl(resolveUrl(endpoint + "Avatar?v=" + Date.now()));
        image.hidden = false;
    }

    fields.addEventListener("submit", async event => {
        event.preventDefault();
        controls.disabled = true;
        try {
            showFields(await service.Update({
                FirstName: firstName.value, LastName: lastName.value, CompanyLabel: companyLabel.value
            }, undefined, options));
            status.textContent = text.Saved;
        } catch (error) {
            status.textContent = error?.Error?.Message ?? text.RequestFailed;
        } finally {
            controls.disabled = false;
        }
    });

    root.querySelector("#PersonalProfileExport").addEventListener("click", () => {
        if (guardSessionNavigation())
            postToService({ url: sessionBoundUrl(resolveUrl(endpoint + "Export")), request: {}, target: "_blank" });
    });

    avatarForm.addEventListener("submit", async event => {
        event.preventDefault();
        const file = fileInput.files?.[0];
        if (!file) return;
        const form = new FormData();
        form.set("File", file);
        const csrf = getCookie("CSRF-TOKEN");
        avatarControls.disabled = true;
        try {
            const reply = await fetch(resolveUrl(endpoint + "UploadAvatar"), {
                method: "POST", body: form, credentials: "same-origin",
                headers: { Accept: "application/json", ...(csrf ? { "X-CSRF-TOKEN": csrf } : {}) }
            });
            const result = await reply.json() as ServiceResponse;
            if (!reply.ok || result.Error) {
                status.textContent = result.Error?.Message ?? text.RequestFailed;
                return;
            }
            showAvatar();
            fileInput.value = "";
            status.textContent = text.AvatarSaved;
        } catch {
            status.textContent = text.RequestFailed;
        } finally {
            avatarControls.disabled = false;
        }
    });

    try {
        const profile = await service.Retrieve({}, undefined, options);
        showFields(profile);
        if (profile.HasAvatar) showAvatar();
        controls.disabled = avatarControls.disabled = false;
    } catch (error) {
        status.textContent = error?.Error?.Message ?? text.RequestFailed;
    }
}
