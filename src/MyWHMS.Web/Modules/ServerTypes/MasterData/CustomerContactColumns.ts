import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { CustomerContactRow } from "./CustomerContactRow";

export interface CustomerContactColumns {
    Id: Column<CustomerContactRow>;
    Number: Column<CustomerContactRow>;
    Name: Column<CustomerContactRow>;
    Description: Column<CustomerContactRow>;
    JobTitle: Column<CustomerContactRow>;
    PhoneNumber: Column<CustomerContactRow>;
    EmailAddress: Column<CustomerContactRow>;
    CustomerId: Column<CustomerContactRow>;
    CustomerNumber: Column<CustomerContactRow>;
}

export class CustomerContactColumns extends ColumnsBase<CustomerContactRow> {
    static readonly columnsKey = 'MasterData.CustomerContact';
    static readonly Fields = fieldsProxy<CustomerContactColumns>();
}