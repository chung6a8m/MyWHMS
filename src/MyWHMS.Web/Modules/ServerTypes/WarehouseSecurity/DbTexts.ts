import { proxyTexts } from "@serenity-is/corelib";

export const WarehouseSecurityDbTexts: {
    asKey(): typeof WarehouseSecurityDbTexts;
    asTry(): typeof WarehouseSecurityDbTexts;
    UserWarehouseGrant: {
        asKey(): typeof WarehouseSecurityDbTexts.UserWarehouseGrant;
        asTry(): typeof WarehouseSecurityDbTexts.UserWarehouseGrant;
        readonly AllWarehouses: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly UserId: string;
        readonly Username: string;
        readonly WarehouseId: string;
        readonly WarehouseName: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.WarehouseSecurity.', {
    UserWarehouseGrant: {}
}) as any;