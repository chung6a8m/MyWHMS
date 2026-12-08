import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { SalesOrderColumns, SalesOrderRow, SalesOrderService } from "../ServerTypes/Sales";
import { openSalesOrder } from "./SalesOrderDialog";
import { orderStatus } from "./SalesDialog";

class SalesOrderGrid extends EntityGrid<SalesOrderRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Sales.");

    protected override getColumnsKey() { return SalesOrderColumns.columnsKey; }
    protected override getRowDefinition() { return SalesOrderRow; }
    protected override getService() { return SalesOrderService.baseUrl; }

    protected override getButtons() {
        return appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "SalesOrder");
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "State").format = ctx => htmlEncode(orderStatus(ctx.value));
        return columns;
    }

    protected override editItem(entityOrId: SalesOrderRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        void openSalesOrder(id, () => this.refresh()).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }
}

export default () => gridPageInit(SalesOrderGrid);
