import { ExcelExportGrid } from "../../Common/ExcelExportGrid";
import { CustomerColumns, CustomerRow, CustomerService } from "../../ServerTypes/MasterData";
import { CustomerDialog } from "./CustomerDialog";

export class CustomerGrid extends ExcelExportGrid<CustomerRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return CustomerColumns.columnsKey; }
    protected override getDialogType() { return CustomerDialog; }
    protected override getRowDefinition() { return CustomerRow; }
    protected override getService() { return CustomerService.baseUrl; }
}
