import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { CustomerRow } from "./CustomerRow";

export interface CustomerColumns {
    Id: Column<CustomerRow>;
    Number: Column<CustomerRow>;
    Name: Column<CustomerRow>;
    Description: Column<CustomerRow>;
    Street: Column<CustomerRow>;
    City: Column<CustomerRow>;
    State: Column<CustomerRow>;
    ZipCode: Column<CustomerRow>;
    Country: Column<CustomerRow>;
    PhoneNumber: Column<CustomerRow>;
    FaxNumber: Column<CustomerRow>;
    EmailAddress: Column<CustomerRow>;
    Website: Column<CustomerRow>;
    WhatsApp: Column<CustomerRow>;
    LinkedIn: Column<CustomerRow>;
    Facebook: Column<CustomerRow>;
    Instagram: Column<CustomerRow>;
    TwitterX: Column<CustomerRow>;
    TikTok: Column<CustomerRow>;
    CustomerGroupName: Column<CustomerRow>;
    CustomerCategoryName: Column<CustomerRow>;
}

export class CustomerColumns extends ColumnsBase<CustomerRow> {
    static readonly columnsKey = 'MasterData.Customer';
    static readonly Fields = fieldsProxy<CustomerColumns>();
}