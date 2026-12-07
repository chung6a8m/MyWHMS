import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { NumberSequenceRow } from "./NumberSequenceRow";

export interface NumberSequenceColumns {
    Id: Column<NumberSequenceRow>;
    SequenceKey: Column<NumberSequenceRow>;
    Prefix: Column<NumberSequenceRow>;
    LastValue: Column<NumberSequenceRow>;
}

export class NumberSequenceColumns extends ColumnsBase<NumberSequenceRow> {
    static readonly columnsKey = 'Settings.NumberSequence';
    static readonly Fields = fieldsProxy<NumberSequenceColumns>();
}