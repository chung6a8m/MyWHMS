import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { CompanySettingsColumns, CompanySettingsRow, CompanySettingsService } from "../../ServerTypes/Settings";
import { CompanySettingsDialog } from "./CompanySettingsDialog";

export class CompanySettingsGrid extends ExcelExportGrid<CompanySettingsRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Settings.");

    protected override getColumnsKey() { return CompanySettingsColumns.columnsKey; }
    protected override getDialogType() { return CompanySettingsDialog; }
    protected override getRowDefinition() { return CompanySettingsRow; }
    protected override getService() { return CompanySettingsService.baseUrl; }
}
