import { EntityGrid } from "@serenity-is/corelib";
import { WarehouseColumns, WarehouseRow, WarehouseService } from "../../ServerTypes/MasterData";
import { WarehouseDialog } from "./WarehouseDialog";

export class WarehouseGrid extends EntityGrid<WarehouseRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return WarehouseColumns.columnsKey; }
    protected override getDialogType() { return WarehouseDialog; }
    protected override getRowDefinition() { return WarehouseRow; }
    protected override getService() { return WarehouseService.baseUrl; }
}
