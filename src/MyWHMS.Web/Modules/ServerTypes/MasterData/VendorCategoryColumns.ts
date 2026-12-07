import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { VendorCategoryRow } from "./VendorCategoryRow";

export interface VendorCategoryColumns {
    Id: Column<VendorCategoryRow>;
    Name: Column<VendorCategoryRow>;
    Description: Column<VendorCategoryRow>;
}

export class VendorCategoryColumns extends ColumnsBase<VendorCategoryRow> {
    static readonly columnsKey = 'MasterData.VendorCategory';
    static readonly Fields = fieldsProxy<VendorCategoryColumns>();
}