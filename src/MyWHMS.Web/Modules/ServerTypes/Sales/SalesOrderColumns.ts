import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { SalesOrderRow } from "./SalesOrderRow";

export interface SalesOrderColumns {
    Number: Column<SalesOrderRow>;
    WarehouseName: Column<SalesOrderRow>;
    CustomerName: Column<SalesOrderRow>;
    OrderDate: Column<SalesOrderRow>;
    State: Column<SalesOrderRow>;
}

export class SalesOrderColumns extends ColumnsBase<SalesOrderRow> {
    static readonly columnsKey = 'Sales.SalesOrder';
    static readonly Fields = fieldsProxy<SalesOrderColumns>();
}