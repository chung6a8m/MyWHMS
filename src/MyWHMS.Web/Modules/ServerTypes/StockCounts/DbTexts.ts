import { proxyTexts } from "@serenity-is/corelib";

export const StockCountsDbTexts: {
    asKey(): typeof StockCountsDbTexts;
    asTry(): typeof StockCountsDbTexts;
    StockCount: {
        asKey(): typeof StockCountsDbTexts.StockCount;
        asTry(): typeof StockCountsDbTexts.StockCount;
        readonly ConfirmedCurrency: string;
        readonly DocumentDate: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly HasVariance: string;
        readonly Id: string;
        readonly Number: string;
        readonly Revision: string;
        readonly State: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.StockCounts.', {
    StockCount: {}
}) as any;