import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { VendorRow } from "./VendorRow";

export interface VendorColumns {
    Id: Column<VendorRow>;
    Number: Column<VendorRow>;
    Name: Column<VendorRow>;
    Description: Column<VendorRow>;
    Street: Column<VendorRow>;
    City: Column<VendorRow>;
    State: Column<VendorRow>;
    ZipCode: Column<VendorRow>;
    Country: Column<VendorRow>;
    PhoneNumber: Column<VendorRow>;
    FaxNumber: Column<VendorRow>;
    EmailAddress: Column<VendorRow>;
    Website: Column<VendorRow>;
    WhatsApp: Column<VendorRow>;
    LinkedIn: Column<VendorRow>;
    Facebook: Column<VendorRow>;
    Instagram: Column<VendorRow>;
    TwitterX: Column<VendorRow>;
    TikTok: Column<VendorRow>;
    VendorGroupName: Column<VendorRow>;
    VendorCategoryName: Column<VendorRow>;
}

export class VendorColumns extends ColumnsBase<VendorRow> {
    static readonly columnsKey = 'MasterData.Vendor';
    static readonly Fields = fieldsProxy<VendorColumns>();
}