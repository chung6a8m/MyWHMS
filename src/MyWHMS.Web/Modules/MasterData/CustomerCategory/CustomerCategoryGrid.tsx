import { EntityGrid } from "@serenity-is/corelib";
import { CustomerCategoryColumns, CustomerCategoryRow, CustomerCategoryService } from "../../ServerTypes/MasterData";
import { CustomerCategoryDialog } from "./CustomerCategoryDialog";

export class CustomerCategoryGrid extends EntityGrid<CustomerCategoryRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.MasterData.");

    protected override getColumnsKey() { return CustomerCategoryColumns.columnsKey; }
    protected override getDialogType() { return CustomerCategoryDialog; }
    protected override getRowDefinition() { return CustomerCategoryRow; }
    protected override getService() { return CustomerCategoryService.baseUrl; }
}
