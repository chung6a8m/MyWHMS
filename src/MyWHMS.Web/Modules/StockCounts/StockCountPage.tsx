import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { StockCountColumns, StockCountRow, StockCountService } from "../ServerTypes/StockCounts";
import { canEditStockCountDraft, openStockCount, stockCountStatus } from "./StockCountDialog";

class StockCountGrid extends EntityGrid<StockCountRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.StockCounts.");

    protected override getColumnsKey() { return StockCountColumns.columnsKey; }
    protected override getRowDefinition() { return StockCountRow; }
    protected override getService() { return StockCountService.baseUrl; }

    protected override getButtons() {
        const buttons = appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "StockCount");
        return canEditStockCountDraft("Create") ? buttons : buttons.filter(button => !button.cssClass?.includes("add-button"));
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "State").format = context => htmlEncode(stockCountStatus(context.value));
        return columns;
    }

    protected override editItem(entityOrId: StockCountRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        if (!id && !canEditStockCountDraft("Create")) return;
        void openStockCount(id, () => this.refresh()).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }
}

export default () => gridPageInit(StockCountGrid);
