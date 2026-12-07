import { proxyTexts } from "@serenity-is/corelib";

export const MasterDataDbTexts: {
    asKey(): typeof MasterDataDbTexts;
    asTry(): typeof MasterDataDbTexts;
    Customer: {
        asKey(): typeof MasterDataDbTexts.Customer;
        asTry(): typeof MasterDataDbTexts.Customer;
        readonly City: string;
        readonly Country: string;
        readonly CustomerCategoryId: string;
        readonly CustomerCategoryName: string;
        readonly CustomerGroupId: string;
        readonly CustomerGroupName: string;
        readonly Description: string;
        readonly EmailAddress: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Facebook: string;
        readonly FaxNumber: string;
        readonly Id: string;
        readonly Instagram: string;
        readonly LinkedIn: string;
        readonly Name: string;
        readonly Number: string;
        readonly PhoneNumber: string;
        readonly State: string;
        readonly Street: string;
        readonly TikTok: string;
        readonly TwitterX: string;
        readonly Website: string;
        readonly WhatsApp: string;
        readonly ZipCode: string;
    };
    CustomerCategory: {
        asKey(): typeof MasterDataDbTexts.CustomerCategory;
        asTry(): typeof MasterDataDbTexts.CustomerCategory;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
    CustomerContact: {
        asKey(): typeof MasterDataDbTexts.CustomerContact;
        asTry(): typeof MasterDataDbTexts.CustomerContact;
        readonly CustomerId: string;
        readonly CustomerNumber: string;
        readonly Description: string;
        readonly EmailAddress: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly JobTitle: string;
        readonly Name: string;
        readonly Number: string;
        readonly PhoneNumber: string;
    };
    CustomerGroup: {
        asKey(): typeof MasterDataDbTexts.CustomerGroup;
        asTry(): typeof MasterDataDbTexts.CustomerGroup;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
    Product: {
        asKey(): typeof MasterDataDbTexts.Product;
        asTry(): typeof MasterDataDbTexts.Product;
        readonly BaseUnitMeasureId: string;
        readonly BaseUnitMeasureName: string;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
        readonly Number: string;
        readonly Physical: string;
        readonly ProductGroupId: string;
        readonly ProductGroupName: string;
        readonly UnitPrice: string;
        readonly UnitPriceDisplay: string;
        readonly UnitPriceText: string;
    };
    ProductGroup: {
        asKey(): typeof MasterDataDbTexts.ProductGroup;
        asTry(): typeof MasterDataDbTexts.ProductGroup;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
    ProductUnitConversion: {
        asKey(): typeof MasterDataDbTexts.ProductUnitConversion;
        asTry(): typeof MasterDataDbTexts.ProductUnitConversion;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Factor: string;
        readonly FactorText: string;
        readonly Id: string;
        readonly ProductId: string;
        readonly ProductNumber: string;
        readonly UnitMeasureId: string;
        readonly UnitMeasureName: string;
    };
    UnitMeasure: {
        asKey(): typeof MasterDataDbTexts.UnitMeasure;
        asTry(): typeof MasterDataDbTexts.UnitMeasure;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
    Vendor: {
        asKey(): typeof MasterDataDbTexts.Vendor;
        asTry(): typeof MasterDataDbTexts.Vendor;
        readonly City: string;
        readonly Country: string;
        readonly Description: string;
        readonly EmailAddress: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Facebook: string;
        readonly FaxNumber: string;
        readonly Id: string;
        readonly Instagram: string;
        readonly LinkedIn: string;
        readonly Name: string;
        readonly Number: string;
        readonly PhoneNumber: string;
        readonly State: string;
        readonly Street: string;
        readonly TikTok: string;
        readonly TwitterX: string;
        readonly VendorCategoryId: string;
        readonly VendorCategoryName: string;
        readonly VendorGroupId: string;
        readonly VendorGroupName: string;
        readonly Website: string;
        readonly WhatsApp: string;
        readonly ZipCode: string;
    };
    VendorCategory: {
        asKey(): typeof MasterDataDbTexts.VendorCategory;
        asTry(): typeof MasterDataDbTexts.VendorCategory;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
    VendorContact: {
        asKey(): typeof MasterDataDbTexts.VendorContact;
        asTry(): typeof MasterDataDbTexts.VendorContact;
        readonly Description: string;
        readonly EmailAddress: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly JobTitle: string;
        readonly Name: string;
        readonly Number: string;
        readonly PhoneNumber: string;
        readonly VendorId: string;
        readonly VendorNumber: string;
    };
    VendorGroup: {
        asKey(): typeof MasterDataDbTexts.VendorGroup;
        asTry(): typeof MasterDataDbTexts.VendorGroup;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
    Warehouse: {
        asKey(): typeof MasterDataDbTexts.Warehouse;
        asTry(): typeof MasterDataDbTexts.Warehouse;
        readonly Description: string;
        readonly EntityPlural: string;
        readonly EntitySingular: string;
        readonly Id: string;
        readonly Name: string;
    };
} = /*#__PURE__*/ proxyTexts({}, 'Db.MasterData.', {
    Customer: {},
    CustomerCategory: {},
    CustomerContact: {},
    CustomerGroup: {},
    Product: {},
    ProductGroup: {},
    ProductUnitConversion: {},
    UnitMeasure: {},
    Vendor: {},
    VendorCategory: {},
    VendorContact: {},
    VendorGroup: {},
    Warehouse: {}
}) as any;