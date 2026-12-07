import { proxyTexts } from "@serenity-is/corelib";

export const SalesDbTexts: {
    asKey(): typeof SalesDbTexts;
    asTry(): typeof SalesDbTexts;
    SalesDelivery: {
        asKey(): typeof SalesDbTexts.SalesDelivery;
        asTry(): typeof SalesDbTexts.SalesDelivery;
        readonly ConfirmedCurrency: string;
        readonly DocumentDate: string;
        readonly DocumentId: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Number: string;
        readonly Revision: string;
        readonly SalesOrderId: string;
        readonly SalesOrderKey: string;
        readonly SalesOrderNumber: string;
        readonly State: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
    SalesOrder: {
        asKey(): typeof SalesDbTexts.SalesOrder;
        asTry(): typeof SalesDbTexts.SalesOrder;
        readonly ConfirmedCurrency: string;
        readonly CustomerId: string;
        readonly CustomerName: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Number: string;
        readonly OrderDate: string;
        readonly Revision: string;
        readonly State: string;
        readonly Subtotal: string;
        readonly TaxAmount: string;
        readonly TaxId: string;
        readonly TaxRate: string;
        readonly Total: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.Sales.', {
    SalesDelivery: {},
    SalesOrder: {}
}) as any;