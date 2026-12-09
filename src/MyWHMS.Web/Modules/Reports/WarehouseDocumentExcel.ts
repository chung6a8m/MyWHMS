import { DataGrid, postToService, resolveServiceUrl, ToolButton } from "@serenity-is/corelib";
import { ExcelExportHelper } from "@serenity-is/extensions";
import { guardSessionNavigation, sessionBoundUrl } from "../Common/Authentication/SessionManager";
import { actionButton, warehousePermission } from "../Common/CommercialDocuments/CommercialDialog";
import { WarehouseDocumentExportTexts as text } from "../ServerTypes/Reports";

const service = "Reports/WarehouseDocumentExport";

type DocumentList =
    "PurchaseOrder" | "PurchaseReceipt" | "SalesOrder" | "SalesDelivery" |
    "WarehouseTransfer" | "StockAdjustment" | "StockCount" | "CommercialReturn";

type DocumentEditor = Exclude<DocumentList, "WarehouseTransfer"> | "TransferDispatch" | "TransferReceipt";

function canExport() {
    return warehousePermission("View") && warehousePermission("Export");
}

export function appendDocumentListExcel(
    buttons: ToolButton[], grid: DataGrid<any>, onViewSubmit: () => boolean, kind: DocumentList
) {
    if (canExport())
        buttons.push(ExcelExportHelper.createToolButton({
            grid, onViewSubmit: () => guardSessionNavigation() && onViewSubmit(), title: text.ExportList,
            service: sessionBoundUrl(resolveServiceUrl(`${service}/${kind}/ListExcel`))
        }));
    return buttons;
}

export function appendDocumentDetailExcel(
    actions: HTMLElement, kind: DocumentEditor, id?: string, revision?: string, label = text.ExportLines
) {
    if (!id || !canExport())
        return;

    actions.append(actionButton(label, () => {
        if (guardSessionNavigation())
            postToService({
                url: sessionBoundUrl(resolveServiceUrl(`${service}/${kind}/DetailExcel`)),
                request: { Id: id, Revision: revision }, target: "_blank"
            });
    }));
}

export function receiptExcelLabel(revision?: string) {
    return revision ? text.ExportReceiptRevision.replace("{0}", revision) : text.ExportReceiptLines;
}
