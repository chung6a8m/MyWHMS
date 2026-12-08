import { EntityGrid, gridPageInit, htmlEncode } from "@serenity-is/corelib";
import { appendDocumentListExcel } from "../Reports/WarehouseDocumentExcel";
import { warehousePermission } from "../Common/CommercialDocuments/CommercialDialog";
import { CommercialReturnColumns, CommercialReturnRow, CommercialReturnService } from "../ServerTypes/Returns";
import { openCommercialReturn, returnKind, returnStatus } from "./CommercialReturnDialog";

class CommercialReturnGrid extends EntityGrid<CommercialReturnRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Returns.");

    protected override getColumnsKey() { return CommercialReturnColumns.columnsKey; }
    protected override getRowDefinition() { return CommercialReturnRow; }
    protected override getService() { return CommercialReturnService.baseUrl; }

    protected override getButtons() {
        return appendDocumentListExcel(super.getButtons(), this, () => this.onViewSubmit(), "CommercialReturn");
    }

    protected override getColumns() {
        const columns = super.getColumns();
        columns.find(column => column.field === "Kind").format = context => htmlEncode(returnKind(context.value));
        columns.find(column => column.field === "State").format = context => htmlEncode(returnStatus(context.value));
        return columns;
    }

    protected override editItem(entityOrId: CommercialReturnRow | string) {
        const id = typeof entityOrId === "string" ? entityOrId : entityOrId?.Id;
        if (!id && !warehousePermission("Create")) return;
        void openCommercialReturn(id, () => this.refresh()).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
        });
    }
}

export default () => gridPageInit(CommercialReturnGrid);
