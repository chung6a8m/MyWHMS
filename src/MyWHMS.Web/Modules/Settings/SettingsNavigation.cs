using Serenity.Navigation;
using MyPages = MyWHMS.Settings.Pages;

[assembly: NavigationMenu(2100, "Settings", "fa-cogs")]
[assembly: NavigationLink(int.MaxValue, "Settings/Company Settings", typeof(MyPages.CompanySettingsPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "Settings/Tax", typeof(MyPages.TaxPage), icon: null)]
[assembly: NavigationLink(int.MaxValue, "Settings/Number Sequence", typeof(MyPages.NumberSequencePage), icon: null)]
