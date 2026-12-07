import { EntityGrid } from "@serenity-is/corelib";
import { UnitMeasureColumns, UnitMeasureRow, UnitMeasureService } from "../../ServerTypes/MasterData";
import { UnitMeasureDialog } from "./UnitMeasureDialog";

export class UnitMeasureGrid extends EntityGrid<UnitMeasureRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return UnitMeasureColumns.columnsKey; }
    protected override getDialogType() { return UnitMeasureDialog; }
    protected override getRowDefinition() { return UnitMeasureRow; }
    protected override getService() { return UnitMeasureService.baseUrl; }
}
