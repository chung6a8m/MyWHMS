import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { WarehouseTransferColumns, WarehouseTransferRow, WarehouseTransferService } from "../ServerTypes/Transfers";
import { canEditTransferDraft, openWarehouseTransfer, transferStatus } from "./WarehouseTransferDialog";

class WarehouseTransferGrid extends EntityGrid<WarehouseTransferRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Transfers.");

    protected override getColumnsKey() { return WarehouseTransferColumns.columnsKey; }
    protected override getRowDefinition() { return WarehouseTransferRow; }
    protected override getService() { return WarehouseTransferService.baseUrl; }

    protected override getButtons() {
        const buttons = appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "WarehouseTransfer");
        return canEditTransferDraft("Create") ? buttons : buttons.filter(button => !button.cssClass?.includes("add-button"));
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "State").format = context => htmlEncode(transferStatus(context.value));
        return columns;
    }

    protected override editItem(entityOrId: WarehouseTransferRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        if (!id && !canEditTransferDraft("Create")) return;
        void openWarehouseTransfer(id, () => this.refresh()).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }
}

export default () => gridPageInit(WarehouseTransferGrid);
