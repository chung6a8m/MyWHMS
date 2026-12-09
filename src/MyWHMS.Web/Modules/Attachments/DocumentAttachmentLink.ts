import { Authorization, localText, resolveUrl } from "@serenity-is/corelib";
import { guardSessionNavigation, sessionBoundUrl } from "../Common/Authentication/SessionManager";

export function appendAttachmentLink(container: HTMLElement, kind: string, id: string | undefined) {
    if (!id || !Authorization.hasPermission("Warehouse:View")) return;

    const params = new URLSearchParams({ OwnerKind: kind, OwnerId: id });
    const link = document.createElement("a");
    link.className = "btn btn-outline-secondary";
    link.href = sessionBoundUrl(resolveUrl("~/Attachments/WarehouseAttachment") + "?" + params);
    link.addEventListener("click", guardSessionNavigation);
    link.target = "_blank";
    link.rel = "noopener";
    link.textContent = localText("Site.Attachments.Title");
    container.append(link);
}
