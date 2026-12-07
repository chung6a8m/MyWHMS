using Serenity.Navigation;
using MyPages = MyWHMS.MasterData.Pages;

[assembly: NavigationMenu(2000, "MasterData", "fa-cubes")]
[assembly: NavigationLink(int.MaxValue, "MasterData/Warehouse", typeof(MyPages.WarehousePage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Unit Measure", typeof(MyPages.UnitMeasurePage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Product Group", typeof(MyPages.ProductGroupPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Product", typeof(MyPages.ProductPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Product Unit Conversion", typeof(MyPages.ProductUnitConversionPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Customer Group", typeof(MyPages.CustomerGroupPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Customer Category", typeof(MyPages.CustomerCategoryPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Customer", typeof(MyPages.CustomerPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Customer Contact", typeof(MyPages.CustomerContactPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Vendor Group", typeof(MyPages.VendorGroupPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Vendor Category", typeof(MyPages.VendorCategoryPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Vendor", typeof(MyPages.VendorPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "MasterData/Vendor Contact", typeof(MyPages.VendorContactPage), icon: null)]
