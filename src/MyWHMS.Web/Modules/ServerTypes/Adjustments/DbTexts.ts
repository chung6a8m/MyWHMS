import { proxyTexts } from "@serenity-is/corelib";

export const AdjustmentsDbTexts: {
    asKey(): typeof AdjustmentsDbTexts;
    asTry(): typeof AdjustmentsDbTexts;
    StockAdjustment: {
        asKey(): typeof AdjustmentsDbTexts.StockAdjustment;
        asTry(): typeof AdjustmentsDbTexts.StockAdjustment;
        readonly ConfirmedCurrency: string;
        readonly DocumentDate: string;
        readonly DocumentId: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Kind: string;
        readonly Number: string;
        readonly Reason: string;
        readonly Revision: string;
        readonly ScrapWarehouseId: string;
        readonly ScrapWarehouseName: string;
        readonly State: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.Adjustments.', {
    StockAdjustment: {}
}) as any;