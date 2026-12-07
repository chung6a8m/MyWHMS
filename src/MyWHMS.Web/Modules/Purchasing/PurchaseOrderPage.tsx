import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { PurchaseOrderColumns, PurchaseOrderRow, PurchaseOrderService } from "../ServerTypes/Purchasing";
import { openPurchaseOrder } from "./PurchaseOrderDialog";
import { orderStatus } from "./PurchasingDialog";

class PurchaseOrderGrid extends EntityGrid<PurchaseOrderRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Purchasing.");

    protected override getColumnsKey() { return PurchaseOrderColumns.columnsKey; }
    protected override getRowDefinition() { return PurchaseOrderRow; }
    protected override getService() { return PurchaseOrderService.baseUrl; }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "State").format = ctx => htmlEncode(orderStatus(ctx.value));
        return columns;
    }

    protected override editItem(entityOrId: PurchaseOrderRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        void openPurchaseOrder(id, () => this.refresh()).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }
}

export default () => gridPageInit(PurchaseOrderGrid);
