using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serenity.Extensions.DependencyInjection;

namespace MyWHMS;

public partial class Startup
{
    public Startup(IConfiguration configuration, IWebHostEnvironment hostEnvironment)
    {
        Configuration = configuration;
        HostEnvironment = hostEnvironment;
        RegisterDataProviders();
    }

    public IConfiguration Configuration { get; }
    public IWebHostEnvironment HostEnvironment { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddApplicationPartsFeatureToggles(Configuration, disableUnknown: true);
        services.AddApplicationPartsTypeSource();
        services.ConfigureSections(Configuration);

        // the ForwardedHeaders section, e.g. the known proxies (like a CDN) to accept the forwarded headers from
        services.AddForwardedHeadersSettings();

        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture("vi-VN");
            options.SupportedUICultures = AppServices.UserCultureProvider.SupportedCultures;
            options.SupportedCultures = AppServices.UserCultureProvider.SupportedCultures;
            options.RequestCultureProviders.Insert(Math.Max(options.RequestCultureProviders.Count - 1, 0),
                new AppServices.UserCultureProvider()); // insert it before AcceptLanguage header provider
        });

        var dpBuilder = services.AddDataProtection();
        if (LaptopTrialToken() is { } trialToken && OperatingSystem.IsWindows())
        {
            services.AddHostedService(sp => new LaptopTrialLifetime(trialToken,
                sp.GetRequiredService<IHostApplicationLifetime>()));
            dpBuilder.ProtectKeysWithDpapi().SetApplicationName("MyWHMS.LaptopTrial." +
                Configuration["LaptopTrial:DatabaseIdentity"]);
        }
        if (Configuration["DataProtection:FolderPath"] is string { Length: > 0 } dpFolder)
        {
            var dpDirInfo = new System.IO.DirectoryInfo(System.IO.Path.Combine(HostEnvironment.ContentRootPath, dpFolder));
            if (!dpDirInfo.Exists)
                dpDirInfo.Create();
            dpBuilder.PersistKeysToFileSystem(dpDirInfo);
        }

        services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
        services.AddAccountRateLimiter();
        services.Configure<JsonOptions>(options => JSON.Defaults.Populate(options.JsonSerializerOptions));
        services.Configure<UserEntityOptions>(options => options.RowType = typeof(Administration.UserRow));

        services.AddControllersWithViews(options =>
        {
            options.Filters.Add(new Common.SessionRequestFilter());
            options.Filters.Add<AutoValidateAntiforgeryIgnoreBearerAttribute>();
            options.Filters.Add<AntiforgeryCookieResultFilterAttribute>();
        });
        services.AddServiceEndpointConventions();

        services.AddAuthentication(o =>
        {
            o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            o.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            o.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        }).AddCookie(o =>
        {
            o.Cookie.Name = ".AspNetAuth";
            o.LoginPath = new PathString("/Account/Login/");
            o.AccessDeniedPath = new PathString("/Account/AccessDenied");
            o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            o.SlidingExpiration = true;
            o.Events.OnCheckSlidingExpiration = context =>
            {
                var expectedAccount = Common.SessionRequestFilter.ExpectedAccount(context.Request);
                if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<Membership.Pages.PassiveSessionCheckAttribute>() is not null ||
                    (expectedAccount is not null && !string.Equals(expectedAccount, context.Principal.GetIdentifier(), StringComparison.Ordinal)))
                    context.ShouldRenew = false;
                return Task.CompletedTask;
            };
            o.Events.OnValidatePrincipal = async context =>
            {
                var userId = context.Principal.GetIdentifier();
                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRetrieveService>();
                if (userId is not null && users.ById(userId) is { IsActive: 1 })
                    return;

                context.HttpContext.Items[Common.SessionRequestFilter.InactiveAccount] = true;
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
            };
        });

        services.AddLogging(loggingBuilder =>
        {
            loggingBuilder.AddConfiguration(Configuration.GetSection("Logging"));
            loggingBuilder.AddConsole();
            loggingBuilder.AddDebug();
        });

        services.AddSingleton<IDataMigrations, AppServices.DataMigrations>();
        services.AddSingleton<Attachments.AttachmentPdfProcess>();
        services.AddSingleton<INavigationModelFactory, AppServices.NavigationModelFactory>();
        services.AddSingleton<IPermissionService, AppServices.PermissionService>();
        services.AddScoped<WarehouseSecurity.WarehouseScope>();
        services.AddSingleton<IPermissionKeyLister, AppServices.PermissionKeyLister>();
        services.AddTransient<Administration.UserDataScript>();
        services.AddRoleListService<AppServices.RoleListService>();
        services.AddSingleton<IRolePermissionService, AppServices.RolePermissionService>();
        services.AddSingleton<IUserPasswordValidator, AppServices.UserPasswordValidator>();
        services.AddUserListService<AppServices.UserListService>();
        services.AddUserProvider<AppServices.UserAccessor, AppServices.UserRetrieveService>();

        services.AddClamAVUploadScanner()
            .AddSingleton<IImageProcessor, SkiaSharpImageProcessor>()
            .AddUploadStorage();
        services.AddDynamicScripts()
            .AddCssAndScriptBundling();
        services.AddEmailSender();
        services.AddElevationHandler();
        services.AddHttpContextItemsAccessor();
        services.AddLocalTextInitializer();
        services.AddPasswordStrengthValidator();
        services.AddReporting();
        services.AddServiceHandlers();
    }

    // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        RowFieldsProvider.SetDefaultFrom(app.ApplicationServices);
        app.InitializeLocalTexts();
        app.UseNodeScriptRunner();
        app.UseRequestLocalization();

        if (Configuration["UseForwardedHeaders"] == "True")
            app.UseForwardedHeaders();

        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseExceptionHandler("/Home/Error");
            app.UseHsts();
        }

        app.Use(async (context, next) =>
        {
            context.Response.Headers.XFrameOptions = "SAMEORIGIN";
            context.Response.Headers.Remove("Server");
            await next();
        });

        var laptopTrial = LaptopTrialToken() is not null;
        if (!laptopTrial)
            app.UseHttpsRedirection();
        app.UseEsmAccessControl();
        app.UseStaticFiles();

        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (context.Request.Headers.ContainsKey(Common.SessionRequestFilter.AccountHeader) &&
                (path.StartsWithSegments("/DynamicData", StringComparison.OrdinalIgnoreCase) ||
                 path.StartsWithSegments("/DynJS.axd", StringComparison.OrdinalIgnoreCase)))
            {
                if (Common.SessionRequestFilter.BindingError(context) is { } code)
                {
                    var error = Common.SessionRequestFilter.MakeError(context, code);
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(JSON.Stringify(error));
                    return;
                }
            }
            await next();
        });

        app.UseDynamicScripts();

        app.UseEndpoints(endpoints => {
            endpoints.MapControllers();
        });

        if (!laptopTrial)
            app.ApplicationServices.GetRequiredService<IDataMigrations>().Initialize();
    }

    private string LaptopTrialToken()
    {
        if (!HostEnvironment.IsDevelopment() || !OperatingSystem.IsWindows())
            return null;
        var token = Configuration["LaptopTrial:LifetimeToken"];
        return Guid.TryParseExact(token, "N", out _) ? token : null;
    }

    public static void RegisterDataProviders()
    {
        DbProviderFactories.RegisterFactory("System.Data.SqlClient", SqlClientFactory.Instance);
        DbProviderFactories.RegisterFactory("Microsoft.Data.SqlClient", SqlClientFactory.Instance);
        DbProviderFactories.RegisterFactory("Microsoft.Data.Sqlite", Microsoft.Data.Sqlite.SqliteFactory.Instance);

        // to enable FIREBIRD: add FirebirdSql.Data.FirebirdClient reference, set connections, and uncomment line below
        // DbProviderFactories.RegisterFactory("FirebirdSql.Data.FirebirdClient", FirebirdSql.Data.FirebirdClient.FirebirdClientFactory.Instance);

        // to enable MYSQL: add MySqlConnector reference, set connections, and uncomment line below
        // DbProviderFactories.RegisterFactory("MySqlConnector", MySqlConnector.MySqlConnectorFactory.Instance);

        // to enable POSTGRES: add Npgsql reference, set connections, and uncomment line below
        // DbProviderFactories.RegisterFactory("Npgsql", Npgsql.NpgsqlFactory.Instance);
    }
}
