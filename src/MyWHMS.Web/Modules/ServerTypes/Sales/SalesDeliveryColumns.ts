import { ColumnsBase, fieldsProxy } from "@serenity-is/corelib";
import { Column } from "@serenity-is/sleekgrid";
import { SalesDeliveryRow } from "./SalesDeliveryRow";

export interface SalesDeliveryColumns {
    Number: Column<SalesDeliveryRow>;
    SalesOrderNumber: Column<SalesDeliveryRow>;
    WarehouseName: Column<SalesDeliveryRow>;
    DocumentDate: Column<SalesDeliveryRow>;
    State: Column<SalesDeliveryRow>;
}

export class SalesDeliveryColumns extends ColumnsBase<SalesDeliveryRow> {
    static readonly columnsKey = 'Sales.SalesDelivery';
    static readonly Fields = fieldsProxy<SalesDeliveryColumns>();
}