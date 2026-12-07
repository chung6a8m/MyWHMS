import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { CustomerCategoryRow } from "./CustomerCategoryRow";

export interface CustomerCategoryColumns {
    Id: Column<CustomerCategoryRow>;
    Name: Column<CustomerCategoryRow>;
    Description: Column<CustomerCategoryRow>;
}

export class CustomerCategoryColumns extends ColumnsBase<CustomerCategoryRow> {
    static readonly columnsKey = 'MasterData.CustomerCategory';
    static readonly Fields = fieldsProxy<CustomerCategoryColumns>();
}