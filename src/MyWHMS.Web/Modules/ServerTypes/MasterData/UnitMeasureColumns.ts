import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { UnitMeasureRow } from "./UnitMeasureRow";

export interface UnitMeasureColumns {
    Id: Column<UnitMeasureRow>;
    Name: Column<UnitMeasureRow>;
    Description: Column<UnitMeasureRow>;
}

export class UnitMeasureColumns extends ColumnsBase<UnitMeasureRow> {
    static readonly columnsKey = 'MasterData.UnitMeasure';
    static readonly Fields = fieldsProxy<UnitMeasureColumns>();
}