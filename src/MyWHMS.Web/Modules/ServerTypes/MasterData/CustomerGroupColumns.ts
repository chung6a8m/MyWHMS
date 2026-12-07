import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { CustomerGroupRow } from "./CustomerGroupRow";

export interface CustomerGroupColumns {
    Id: Column<CustomerGroupRow>;
    Name: Column<CustomerGroupRow>;
    Description: Column<CustomerGroupRow>;
}

export class CustomerGroupColumns extends ColumnsBase<CustomerGroupRow> {
    static readonly columnsKey = 'MasterData.CustomerGroup';
    static readonly Fields = fieldsProxy<CustomerGroupColumns>();
}