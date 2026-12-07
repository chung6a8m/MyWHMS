import { EntityGrid } from "@serenity-is/corelib";
import { UserWarehouseGrantColumns, UserWarehouseGrantRow, UserWarehouseGrantService } from "../../ServerTypes/WarehouseSecurity";
import { UserWarehouseGrantDialog } from "./UserWarehouseGrantDialog";

export class UserWarehouseGrantGrid extends EntityGrid<UserWarehouseGrantRow> {
    static override [Symbol.typeInfo] = this.registerClass("MyWHMS.WarehouseSecurity.");

    protected override getColumnsKey() { return UserWarehouseGrantColumns.columnsKey; }
    protected override getDialogType() { return UserWarehouseGrantDialog; }
    protected override getRowDefinition() { return UserWarehouseGrantRow; }
    protected override getService() { return UserWarehouseGrantService.baseUrl; }
}