import { proxyTexts } from "@serenity-is/corelib";

export const PurchasingDbTexts: {
    asKey(): typeof PurchasingDbTexts;
    asTry(): typeof PurchasingDbTexts;
    PurchaseOrder: {
        asKey(): typeof PurchasingDbTexts.PurchaseOrder;
        asTry(): typeof PurchasingDbTexts.PurchaseOrder;
        readonly ConfirmedCurrency: string;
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
        readonly VendorId: string;
        readonly VendorName: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
    PurchaseReceipt: {
        asKey(): typeof PurchasingDbTexts.PurchaseReceipt;
        asTry(): typeof PurchasingDbTexts.PurchaseReceipt;
        readonly ConfirmedCurrency: string;
        readonly DocumentDate: string;
        readonly DocumentId: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Number: string;
        readonly PurchaseOrderId: string;
        readonly PurchaseOrderKey: string;
        readonly PurchaseOrderNumber: string;
        readonly Revision: string;
        readonly State: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.Purchasing.', {
    PurchaseOrder: {},
    PurchaseReceipt: {}
}) as any;