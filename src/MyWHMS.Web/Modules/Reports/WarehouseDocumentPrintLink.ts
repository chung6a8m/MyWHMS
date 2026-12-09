import { resolveUrl } from "@serenity-is/corelib";
import { guardSessionNavigation, sessionBoundUrl } from "../Common/Authentication/SessionManager";
import { el, warehousePermission } from "../Common/CommercialDocuments/CommercialDialog";
import { WarehouseReportUiTexts as text } from "../ServerTypes/Reports";

type PrintableDocument = "PurchaseOrder" | "PurchaseReceipt" | "SalesOrder" | "SalesDelivery" |
    "TransferDispatch" | "TransferReceipt" | "StockAdjustment" | "StockCount";

export function appendWarehouseDocumentPrintLink(actions: HTMLElement, kind: PrintableDocument, id?: string, revision?: string, label?: string) {
    if (!id || !warehousePermission("View") || !warehousePermission("Export"))
        return;

    const link = el("a", "btn btn-outline-secondary", label ?? (kind === "TransferReceipt" ? text.PrintReceipt : text.Print));
    const query = new URLSearchParams({ id });
    if (revision)
        query.set("revision", revision);
    link.href = sessionBoundUrl(resolveUrl("~/Reports/Documents/Print/" + kind) + "?" + query);
    link.addEventListener("click", guardSessionNavigation);
    link.target = "_blank";
    link.rel = "noopener";
    actions.append(link);
}
