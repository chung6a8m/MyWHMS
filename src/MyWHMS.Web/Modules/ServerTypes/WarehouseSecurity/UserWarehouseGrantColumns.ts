import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { UserWarehouseGrantRow } from "./UserWarehouseGrantRow";

export interface UserWarehouseGrantColumns {
    Id: Column<UserWarehouseGrantRow>;
    Username: Column<UserWarehouseGrantRow>;
    WarehouseName: Column<UserWarehouseGrantRow>;
    AllWarehouses: Column<UserWarehouseGrantRow>;
}

export class UserWarehouseGrantColumns extends ColumnsBase<UserWarehouseGrantRow> {
    static readonly columnsKey = 'WarehouseSecurity.UserWarehouseGrant';
    static readonly Fields = fieldsProxy<UserWarehouseGrantColumns>();
}