import { Authorization, EntityGrid } from "@serenity-is/corelib";
import { ExcelExportHelper } from "@serenity-is/extensions";
import { WarehouseColumns, WarehouseRow, WarehouseService } from "../../ServerTypes/MasterData";
import { WarehouseDialog } from "./WarehouseDialog";

export class WarehouseGrid extends EntityGrid<WarehouseRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return WarehouseColumns.columnsKey; }
    protected override getDialogType() { return WarehouseDialog; }
    protected override getRowDefinition() { return WarehouseRow; }
    protected override getService() { return WarehouseService.baseUrl; }

    protected override getButtons() {
        const buttons = super.getButtons();
        if (Authorization.hasPermission("Warehouse:Export")) {
            buttons.push(ExcelExportHelper.createToolButton({
                grid: this,
                service: `${WarehouseService.baseUrl}/ListExcel`
            }));
        }
        return buttons;
    }
}
