import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { SalesDeliveryColumns, SalesDeliveryRow, SalesDeliveryService } from "../ServerTypes/Sales";
import { openSalesDelivery } from "./SalesDeliveryDialog";
import { deliveryStatus, warehousePermission } from "./SalesDialog";

class SalesDeliveryGrid extends EntityGrid<SalesDeliveryRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Sales.");

    protected override getColumnsKey() { return SalesDeliveryColumns.columnsKey; }
    protected override getRowDefinition() { return SalesDeliveryRow; }
    protected override getService() { return SalesDeliveryService.baseUrl; }

    protected override getButtons() {
        return appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "SalesDelivery");
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "State").format = ctx => htmlEncode(deliveryStatus(ctx.value));
        return columns;
    }

    protected override editItem(entityOrId: SalesDeliveryRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        const url = new URL(window.location.href);
        const orderId = !id && warehousePermission("Create") ? url.searchParams.get("order") : undefined;
        if (orderId) {
            url.searchParams.delete("order");
            history.replaceState(null, "", url);
        }
        void openSalesDelivery(id, () => this.refresh(), orderId).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }

    protected override onViewProcessData(response: Parameters<EntityGrid<SalesDeliveryRow>["onViewProcessData"]>[0]) {
        if (new URL(window.location.href).searchParams.has("order") && warehousePermission("Create"))
            queueMicrotask(() => this.editItem({}));
        return super.onViewProcessData(response);
    }
}

export default () => gridPageInit(SalesDeliveryGrid);
