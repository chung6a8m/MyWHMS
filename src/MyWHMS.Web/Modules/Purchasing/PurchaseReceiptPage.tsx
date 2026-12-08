import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { PurchaseReceiptColumns, PurchaseReceiptRow, PurchaseReceiptService } from "../ServerTypes/Purchasing";
import { openPurchaseReceipt } from "./PurchaseReceiptDialog";
import { receiptStatus, warehousePermission } from "./PurchasingDialog";

class PurchaseReceiptGrid extends EntityGrid<PurchaseReceiptRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Purchasing.");

    protected override getColumnsKey() { return PurchaseReceiptColumns.columnsKey; }
    protected override getRowDefinition() { return PurchaseReceiptRow; }
    protected override getService() { return PurchaseReceiptService.baseUrl; }

    protected override getButtons() {
        return appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "PurchaseReceipt");
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "State").format = ctx => htmlEncode(receiptStatus(ctx.value));
        return columns;
    }

    protected override editItem(entityOrId: PurchaseReceiptRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        const url = new URL(window.location.href);
        const orderId = !id && warehousePermission("Create") ? url.searchParams.get("order") : undefined;
        if (orderId) {
            url.searchParams.delete("order");
            history.replaceState(null, "", url);
        }
        void openPurchaseReceipt(id, () => this.refresh(), orderId).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }

    protected override onViewProcessData(response: Parameters<EntityGrid<PurchaseReceiptRow>["onViewProcessData"]>[0]) {
        if (new URL(window.location.href).searchParams.has("order") && warehousePermission("Create"))
            queueMicrotask(() => this.editItem({}));
        return super.onViewProcessData(response);
    }
}

export default () => gridPageInit(PurchaseReceiptGrid);
