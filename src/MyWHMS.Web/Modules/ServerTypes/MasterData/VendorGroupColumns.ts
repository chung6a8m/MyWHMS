import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { VendorGroupRow } from "./VendorGroupRow";

export interface VendorGroupColumns {
    Id: Column<VendorGroupRow>;
    Name: Column<VendorGroupRow>;
    Description: Column<VendorGroupRow>;
}

export class VendorGroupColumns extends ColumnsBase<VendorGroupRow> {
    static readonly columnsKey = 'MasterData.VendorGroup';
    static readonly Fields = fieldsProxy<VendorGroupColumns>();
}