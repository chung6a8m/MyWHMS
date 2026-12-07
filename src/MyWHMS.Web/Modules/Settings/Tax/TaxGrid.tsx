import { EntityGrid } from "@serenity-is/corelib";
import { TaxColumns, TaxRow, TaxService } from "../../ServerTypes/Settings";
import { TaxDialog } from "./TaxDialog";

export class TaxGrid extends EntityGrid<TaxRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.Settings.");

    protected override getColumnsKey() { return TaxColumns.columnsKey; }
    protected override getDialogType() { return TaxDialog; }
    protected override getRowDefinition() { return TaxRow; }
    protected override getService() { return TaxService.baseUrl; }
}
