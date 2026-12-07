import { proxyTexts } from "@serenity-is/corelib";

export const TransfersDbTexts: {
    asKey(): typeof TransfersDbTexts;
    asTry(): typeof TransfersDbTexts;
    WarehouseTransfer: {
        asKey(): typeof TransfersDbTexts.WarehouseTransfer;
        asTry(): typeof TransfersDbTexts.WarehouseTransfer;
        readonly ConfirmedCurrency: string;
        readonly DestinationWarehouseId: string;
        readonly DestinationWarehouseName: string;
        readonly DispatchDocumentId: string;
        readonly DocumentDate: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Number: string;
        readonly ReceiptDate: string;
        readonly ReceiptDocumentId: string;
        readonly Revision: string;
        readonly SourceWarehouseId: string;
        readonly SourceWarehouseName: string;
        readonly State: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.Transfers.', {
    WarehouseTransfer: {}
}) as any;