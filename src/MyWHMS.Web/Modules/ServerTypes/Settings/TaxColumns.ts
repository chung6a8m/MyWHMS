import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { TaxRow } from "./TaxRow";

export interface TaxColumns {
    Id: Column<TaxRow>;
    Name: Column<TaxRow>;
    Description: Column<TaxRow>;
    PercentageText: Column<TaxRow>;
}

export class TaxColumns extends ColumnsBase<TaxRow> {
    static readonly columnsKey = 'Settings.Tax';
    static readonly Fields = fieldsProxy<TaxColumns>();
}