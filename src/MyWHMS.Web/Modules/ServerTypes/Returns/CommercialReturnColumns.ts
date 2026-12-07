import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { CommercialReturnRow } from "./CommercialReturnRow";

export interface CommercialReturnColumns {
    Number: Column<CommercialReturnRow>;
    Kind: Column<CommercialReturnRow>;
    SourceNumber: Column<CommercialReturnRow>;
    WarehouseName: Column<CommercialReturnRow>;
    DocumentDate: Column<CommercialReturnRow>;
    State: Column<CommercialReturnRow>;
}

export class CommercialReturnColumns extends ColumnsBase<CommercialReturnRow> {
    static readonly columnsKey = 'Returns.CommercialReturn';
    static readonly Fields = fieldsProxy<CommercialReturnColumns>();
}