import { Authorization, confirmDialog, getCookie, localText, resolveUrl, ServiceResponse } from "@serenity-is/corelib";
import { guardSessionNavigation, sessionBoundUrl } from "../Common/Authentication/SessionManager";
import { sessionText } from "../Common/Authentication/SessionDialog";
import { WarehouseAttachmentService, WarehouseAttachmentView } from "../ServerTypes/Attachments";

const service = "~/Services/" + WarehouseAttachmentService.baseUrl + "/";
const requestOptions = { blockUI: false, errorMode: "none" } as const;
const pageSize = 50;
const maxBytes = 10 * 1024 * 1024;
const text = (key: string) => localText("Site.Attachments." + key);

export default function warehouseAttachmentPage() {
    const root = document.querySelector<HTMLElement>("#WarehouseAttachment");
    if (!root) return;

    const filter = root.querySelector<HTMLFormElement>("#AttachmentOwnerFilter")!;
    const ownerKind = root.querySelector<HTMLSelectElement>("#AttachmentOwnerKind")!;
    const search = root.querySelector<HTMLInputElement>("#AttachmentOwnerSearch")!;
    const owner = root.querySelector<HTMLSelectElement>("#AttachmentOwnerId")!;
    const next = root.querySelector<HTMLButtonElement>("#AttachmentOwnerNext")!;
    const previous = root.querySelector<HTMLButtonElement>("#AttachmentOwnerPrevious")!;
    const paging = root.querySelector<HTMLElement>("#AttachmentOwnerPaging")!;
    const details = root.querySelector<HTMLElement>("#AttachmentDetails")!;
    const selected = root.querySelector<HTMLElement>("#AttachmentSelected")!;
    const rows = root.querySelector<HTMLTableSectionElement>("#AttachmentList tbody")!;
    const status = root.querySelector<HTMLElement>("#AttachmentStatus")!;
    const uploadForm = root.querySelector<HTMLFormElement>("#AttachmentUploadForm");
    const uploadButton = root.querySelector<HTMLButtonElement>("#AttachmentUpload");
    if (uploadButton) uploadButton.dataset.sessionPermission = "Warehouse:Update";
    const input = root.querySelector<HTMLInputElement>("#AttachmentFile");
    const canRemove = root.dataset.canRemove === "1";
    const url = new URL(window.location.href);
    const requestedKind = url.searchParams.get("OwnerKind");
    const initialId = url.searchParams.get("OwnerId") ?? "";
    if (Array.from(ownerKind.options).some(option => option.value === requestedKind))
        ownerKind.value = requestedKind!;

    let lookupGeneration = 0;
    let listGeneration = 0;
    let offset = 0;
    let searchTerm = "";
    let current: { OwnerKind: string; OwnerId: string } | undefined;

    function announce(key: string) {
        status.textContent = text(key);
    }

    function replaceUrl() {
        url.searchParams.delete("OwnerId");
        url.searchParams.set("OwnerKind", ownerKind.value);
        if (current)
            url.searchParams.set("OwnerId", current.OwnerId);
        history.replaceState(null, "", url);
    }

    function clearDetails() {
        ++listGeneration;
        current = undefined;
        rows.replaceChildren();
        details.hidden = true;
        delete details.dataset.sessionWarehouseIds;
        if (input) input.value = "";
    }

    async function loadOwners(skip: number, restore?: string) {
        const generation = ++lookupGeneration;
        const kind = ownerKind.value;
        clearDetails();
        if (!restore) replaceUrl();
        owner.replaceChildren(new Option(text("ChooseOwner"), ""));
        owner.disabled = next.disabled = previous.disabled = true;
        announce("Loading");
        try {
            const result = await WarehouseAttachmentService.Owners({
                OwnerKind: kind, ContainsText: searchTerm || undefined, Skip: skip, Take: pageSize
            }, undefined, requestOptions);
            if (generation !== lookupGeneration) return;
            offset = skip;
            for (const item of result.Owners ?? []) {
                if (item.Number && item.Id) owner.add(new Option(item.Number, item.Id));
            }
            previous.disabled = skip === 0;
            next.disabled = !result.HasMore;
            paging.hidden = !skip && !result.HasMore;
            owner.disabled = owner.options.length === 1;
            if (restore) await loadFiles(kind, restore);
            else announce(owner.disabled ? "NoOwners" : "SelectOwner");
        } catch {
            if (generation === lookupGeneration) announce("LoadFailed");
        }
    }

    async function loadFiles(kind: string, id: string) {
        const generation = ++listGeneration;
        rows.replaceChildren();
        details.hidden = true;
        delete details.dataset.sessionWarehouseIds;
        current = undefined;
        announce("Loading");
        try {
            const result = await WarehouseAttachmentService.List({ OwnerKind: kind, OwnerId: id },
                undefined, requestOptions);
            if (generation !== listGeneration) return;
            if (!result.OwnerNumber) {
                announce("LoadFailed");
                return;
            }
            const files = result.Files ?? [];
            current = { OwnerKind: kind, OwnerId: id };
            if (!Array.from(owner.options).some(item => item.value === id))
                owner.add(new Option(result.OwnerNumber, id));
            owner.value = id;
            owner.disabled = false;
            selected.textContent = result.OwnerNumber;
            details.dataset.sessionWarehouseIds = (result.WarehouseIds ?? []).join(",");
            for (const item of files) appendRow(item);
            details.hidden = false;
            status.textContent = files.length ? "" : text("NothingAttached");
            replaceUrl();
        } catch {
            if (generation === listGeneration) {
                announce("LoadFailed");
                replaceUrl();
            }
        }
    }

    function appendRow(item: WarehouseAttachmentView) {
        const { Id: id, Name: name, Size: bytes, UploadedUtc: utc } = item;
        if (!id || !name || bytes == null || !utc) return;
        const row = rows.insertRow();
        const link = document.createElement("a");
        link.href = sessionBoundUrl(resolveUrl(service + "Download?id=" + encodeURIComponent(id)));
        link.addEventListener("click", guardSessionNavigation);
        link.textContent = name;
        link.setAttribute("aria-label", text("Download") + " " + name);
        row.insertCell().append(link);
        const size = row.insertCell();
        size.className = "text-end";
        size.textContent = new Intl.NumberFormat(document.documentElement.lang).format(bytes);
        const time = new Date(utc);
        row.insertCell().textContent = Number.isNaN(time.valueOf()) ? utc :
            new Intl.DateTimeFormat(document.documentElement.lang, { dateStyle: "medium", timeStyle: "short" }).format(time);
        if (canRemove && Authorization.hasPermission("Warehouse:Delete")) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "btn btn-sm btn-outline-danger";
            button.dataset.action = "remove";
            button.dataset.sessionPermission = "Warehouse:Delete";
            button.textContent = text("Remove");
            button.setAttribute("aria-label", text("Remove") + " " + name);
            button.addEventListener("click", () => confirmDialog(text("RemovePrompt"), () => void remove(id, button)));
            row.insertCell().append(button);
        }
    }

    async function remove(id: string, button: HTMLButtonElement) {
        const requested = current;
        if (!requested) return;
        if (!Authorization.hasPermission("Warehouse:Delete")) {
            status.textContent = sessionText("ActionAccessRevoked");
            return;
        }
        button.disabled = true;
        try {
            await WarehouseAttachmentService.Remove({ Id: id }, undefined, requestOptions);
            if (requested === current) await loadFiles(requested.OwnerKind, requested.OwnerId);
        } catch (error) {
            if (requested === current) {
                if (error?.fetchResponse?.headers.get("X-MyWHMS-Session-Error") === "ActionAccessRevoked")
                    status.textContent = sessionText("ActionAccessRevoked");
                else
                    announce("RemoveFailed");
            }
        } finally {
            button.disabled = false;
        }
    }

    async function upload() {
        const file = input?.files?.[0];
        const requested = current;
        if (!file || !requested || !uploadButton || !input) return;
        if (!Authorization.hasPermission("Warehouse:Update")) {
            status.textContent = sessionText("ActionAccessRevoked");
            return;
        }
        if (file.size <= 0 || file.size > maxBytes) {
            announce("InvalidUpload");
            return;
        }

        const form = new FormData();
        form.set("OwnerKind", requested.OwnerKind);
        form.set("OwnerId", requested.OwnerId);
        form.set("File", file, file.name);
        const csrf = getCookie("CSRF-TOKEN");
        uploadButton.disabled = input.disabled = true;
        announce("Uploading");
        try {
            const reply = await fetch(resolveUrl(service + "Upload"), {
                method: "POST", body: form, credentials: "same-origin",
                headers: { Accept: "application/json", ...(csrf ? { "X-CSRF-TOKEN": csrf } : {}) }
            });
            const response = await reply.json() as ServiceResponse;
            if (!reply.ok || response.Error) {
                if (requested === current) status.textContent = response.Error?.Message ?? text("UploadFailed");
                return;
            }
            if (requested === current) {
                input.value = "";
                await loadFiles(requested.OwnerKind, requested.OwnerId);
            }
        } catch {
            if (requested === current) announce("UploadFailed");
        } finally {
            uploadButton.disabled = input.disabled = false;
        }
    }

    filter.addEventListener("submit", event => {
        event.preventDefault();
        searchTerm = search.value.trim();
        void loadOwners(0);
    });
    ownerKind.addEventListener("change", () => {
        searchTerm = search.value = "";
        void loadOwners(0);
    });
    owner.addEventListener("change", () => {
        clearDetails();
        if (owner.value) void loadFiles(ownerKind.value, owner.value);
        else {
            announce("SelectOwner");
            replaceUrl();
        }
    });
    previous.addEventListener("click", () => void loadOwners(Math.max(0, offset - pageSize)));
    next.addEventListener("click", () => void loadOwners(offset + pageSize));
    uploadForm?.addEventListener("submit", event => { event.preventDefault(); void upload(); });
    void loadOwners(0, requestedKind === ownerKind.value ? initialId : undefined);
}
