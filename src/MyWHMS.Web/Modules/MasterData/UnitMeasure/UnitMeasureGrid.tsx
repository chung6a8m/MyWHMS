import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { UnitMeasureColumns, UnitMeasureRow, UnitMeasureService } from "../../ServerTypes/MasterData";
import { UnitMeasureDialog } from "./UnitMeasureDialog";

export class UnitMeasureGrid extends ExcelExportGrid<UnitMeasureRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return UnitMeasureColumns.columnsKey; }
    protected override getDialogType() { return UnitMeasureDialog; }
    protected override getRowDefinition() { return UnitMeasureRow; }
    protected override getService() { return UnitMeasureService.baseUrl; }
}
