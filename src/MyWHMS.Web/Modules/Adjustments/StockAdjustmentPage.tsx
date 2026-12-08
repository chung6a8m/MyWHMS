import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { StockAdjustmentColumns, StockAdjustmentRow, StockAdjustmentService } from "../ServerTypes/Adjustments";
import { adjustmentKind, adjustmentStatus, canEditAdjustmentDraft, openStockAdjustment } from "./StockAdjustmentDialog";

class StockAdjustmentGrid extends EntityGrid<StockAdjustmentRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Adjustments.");

    protected override getColumnsKey() { return StockAdjustmentColumns.columnsKey; }
    protected override getRowDefinition() { return StockAdjustmentRow; }
    protected override getService() { return StockAdjustmentService.baseUrl; }

    protected override getButtons() {
        const buttons = appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "StockAdjustment");
        return canEditAdjustmentDraft("Create") ? buttons : buttons.filter(button => !button.cssClass?.includes("add-button"));
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "Kind").format = context => htmlEncode(adjustmentKind(context.value));
        columns.find(column => column.field === "State").format = context => htmlEncode(adjustmentStatus(context.value));
        return columns;
    }

    protected override editItem(entityOrId: StockAdjustmentRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        if (!id && !canEditAdjustmentDraft("Create")) return;
        void openStockAdjustment(id, () => this.refresh()).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }
}

export default () => gridPageInit(StockAdjustmentGrid);
