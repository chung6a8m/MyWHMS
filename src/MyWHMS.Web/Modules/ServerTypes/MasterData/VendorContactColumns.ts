import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { VendorContactRow } from "./VendorContactRow";

export interface VendorContactColumns {
    Id: Column<VendorContactRow>;
    Number: Column<VendorContactRow>;
    Name: Column<VendorContactRow>;
    Description: Column<VendorContactRow>;
    JobTitle: Column<VendorContactRow>;
    PhoneNumber: Column<VendorContactRow>;
    EmailAddress: Column<VendorContactRow>;
    VendorId: Column<VendorContactRow>;
    VendorNumber: Column<VendorContactRow>;
}

export class VendorContactColumns extends ColumnsBase<VendorContactRow> {
    static readonly columnsKey = 'MasterData.VendorContact';
    static readonly Fields = fieldsProxy<VendorContactColumns>();
}