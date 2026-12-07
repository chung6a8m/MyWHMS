import { proxyTexts } from "@serenity-is/corelib";

export const ReturnsDbTexts: {
    asKey(): typeof ReturnsDbTexts;
    asTry(): typeof ReturnsDbTexts;
    CommercialReturn: {
        asKey(): typeof ReturnsDbTexts.CommercialReturn;
        asTry(): typeof ReturnsDbTexts.CommercialReturn;
        readonly ConfirmedCurrency: string;
        readonly DocumentDate: string;
        readonly DocumentId: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Kind: string;
        readonly Number: string;
        readonly Revision: string;
        readonly SourceId: string;
        readonly SourceNumber: string;
        readonly State: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.Returns.', {
    CommercialReturn: {}
}) as any;