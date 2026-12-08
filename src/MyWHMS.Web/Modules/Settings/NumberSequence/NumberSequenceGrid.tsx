import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { NumberSequenceColumns, NumberSequenceRow, NumberSequenceService } from "../../ServerTypes/Settings";
import { NumberSequenceDialog } from "./NumberSequenceDialog";

export class NumberSequenceGrid extends ExcelExportGrid<NumberSequenceRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Settings.");

    protected override getColumnsKey() { return NumberSequenceColumns.columnsKey; }
    protected override getDialogType() { return NumberSequenceDialog; }
    protected override getRowDefinition() { return NumberSequenceRow; }
    protected override getService() { return NumberSequenceService.baseUrl; }
}
