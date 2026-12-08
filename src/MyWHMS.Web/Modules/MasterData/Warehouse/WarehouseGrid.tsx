import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { WarehouseColumns, WarehouseRow, WarehouseService } from "../../ServerTypes/MasterData";
import { WarehouseDialog } from "./WarehouseDialog";

export class WarehouseGrid extends ExcelExportGrid<WarehouseRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return WarehouseColumns.columnsKey; }
    protected override getDialogType() { return WarehouseDialog; }
    protected override getRowDefinition() { return WarehouseRow; }
    protected override getService() { return WarehouseService.baseUrl; }

    protected override getExcelExportPermission() { return "Warehouse:Export"; }
}
