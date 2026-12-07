using System.Data;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.Settings;
using MyWHMS.WarehouseSecurity;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Extensions.DependencyInjection;
using Serenity.Localization;
using Serenity.Services;
using static InventoryFixture;

internal sealed class HistoricalInventoryContracts(
    IDbConnection master,
    IDbConnection poster,
    IRequestContext context,
    int warehouseId,
    int originalUnit,
    int alternateUnit,
    int groupId)
{
    private const decimal TestQuantity = 3.123456m;
    private readonly QuantityPosting posting = new(context);
    private long nextDocumentId;

    internal static void Run(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddTypeSource([typeof(ProductRow).Assembly, typeof(SaveRequest<>).Assembly]);
        services.AddServiceHandlers();
        using var provider = services.BuildServiceProvider();
        RowFieldsProvider.SetDefaultFrom(provider);
        provider.AddBaseTexts();

        using var master = OpenConnection(connectionString);
        using var poster = OpenConnection(connectionString);
        Check("02A-HIST compares independent SQL sessions", !Equals(
            Execute(master, "SELECT @@SPID"), Execute(poster, "SELECT @@SPID")));
        Execute(master, "SET LOCK_TIMEOUT 500");
        Execute(poster, "SET LOCK_TIMEOUT 500");

        var warehouseId = CreateWarehouse(master, "History fixture warehouse");
        var userId = CreateUser(master, "history_fixture");
        AddGrant(master, userId, warehouseId);
        var context = new HistoryContext(provider.GetRequiredService<IBehaviorProvider>(),
            provider.GetRequiredService<ITwoLevelCache>(), provider.GetRequiredService<ITextLocalizer>(), Principal(userId));
        var originalUnit = (int)Execute(master, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('History base unit')")!;
        var alternateUnit = (int)Execute(master, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('History alternate unit')")!;
        var groupId = (int)Execute(master, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('History products')")!;
        var fixture = new HistoricalInventoryContracts(master, poster, context, warehouseId, originalUnit, alternateUnit, groupId);
        fixture.VerifyCurrencyHistory();
        fixture.VerifyProductHistory(new("Physical", "InventoryPhysicalLocked", "ProductNotPhysical",
            originalUnit, false, () => new() { Physical = false }, () => new() { Physical = true },
            "UPDATE dbo.Product SET Physical = 0 WHERE Id = @productId"));
        fixture.VerifyProductHistory(new("BaseUnitMeasureId", "InventoryBaseUnitLocked", "InventoryBaseUnitMismatch",
            alternateUnit, true, () => new() { BaseUnitMeasureId = alternateUnit },
            () => new() { BaseUnitMeasureId = originalUnit },
            "UPDATE dbo.Product SET BaseUnitMeasureId = @alternateUnit WHERE Id = @productId"));
    }

    private void VerifyCurrencyHistory()
    {
        const string test = "02A-HIST BaseCurrency";
        var product = CreateProduct(master, "HIST-CURRENCY", originalUnit, groupId);
        Check($"{test} begins with default VND and no operation or ledger",
            ReadCurrency() == "VND" && (int)Execute(master, "SELECT COUNT(*) FROM dbo.InventoryOperation")! == 0 &&
            (int)Execute(master, "SELECT COUNT(*) FROM dbo.InventoryLedger")! == 0);

        var rolledBack = Request(product, originalUnit);
        Commit(master, work => SaveSettings(work, new() { BusinessTimeZone = "UTC" }));
        Check("02C-DATE timezone is editable before any durable inventory history", ReadTimeZone() == "UTC");
        using (var edit = BusinessUnitOfWork.Begin(master))
        {
            SaveSettings(edit, new() { BusinessTimeZone = "Asia/Ho_Chi_Minh" });
            RejectSql("02C-DATE posting waits behind a pending timezone change", 1222,
                () => PostCommitted(rolledBack));
        }
        Check("02C-DATE rollback preserves the previous committed timezone", ReadTimeZone() == "UTC");
        Commit(master, work => SaveSettings(work, new() { BusinessTimeZone = "Asia/Ho_Chi_Minh" }));
        using (var post = BusinessUnitOfWork.Begin(poster))
        {
            posting.Post(post, rolledBack);
            RejectSql($"{test} edit waits for an uncommitted first post", 1222,
                () => Commit(master, work => SaveSettings(work, new() { BaseCurrency = "EUR" })));
        }
        CheckNoPost($"{test} first post rolls back all writes", rolledBack, product);
        Commit(master, work => SaveSettings(work, new() { BaseCurrency = "EUR" }));
        Check($"{test} can change after first-post rollback", ReadCurrency() == "EUR");

        var editFirst = Request(product, originalUnit);
        using (var edit = BusinessUnitOfWork.Begin(master))
        {
            SaveSettings(edit, new() { BaseCurrency = "USD" });
            RejectSql($"{test} first post waits behind a currency edit", 1222,
                () => PostCommitted(editFirst));
            edit.Commit();
        }
        Check($"{test} master-first edit commits USD", ReadCurrency() == "USD");
        using (var post = BusinessUnitOfWork.Begin(poster))
        {
            posting.Post(post, editFirst);
            Check($"{test} retried first post captures the committed USD",
                ReadOperationCurrency(post.Connection, editFirst) == "USD" &&
                CountLedger(post.Connection, product, originalUnit) == 1);
        }
        // Leave the database without durable history so the post-first case can win the initial race as well.
        CheckNoPost($"{test} rolled-back USD post preserves committed master currency", editFirst, product);
        Check($"{test} currency stays USD after the posting rollback", ReadCurrency() == "USD");
        Commit(master, work => SaveSettings(work, new() { BaseCurrency = "VND" }));

        var postFirst = Request(product, originalUnit, acquisitionCost: 2m);
        using (var edit = BusinessUnitOfWork.Begin(master))
        {
            SaveSettings(edit, new() { BaseCurrency = "EUR" });
            RejectSql($"{test} first post also waits behind a currency edit that rolls back", 1222,
                () => PostCommitted(postFirst));
        }
        Check($"{test} currency edit rolls back to VND", ReadCurrency() == "VND");
        using (var post = BusinessUnitOfWork.Begin(poster))
        {
            posting.Post(post, postFirst);
            RejectSql($"{test} concurrent edit waits for the first durable post", 1222,
                () => Commit(master, work => SaveSettings(work, new() { BaseCurrency = "EUR" })));
            RejectSql("02C-DATE a timezone change waits for the first durable post", 1222,
                () => Commit(master, work => SaveSettings(work, new() { BusinessTimeZone = "UTC" })));
            post.Commit();
        }
        Reject($"{test} retry cannot change currency after first posting", "InventoryCurrencyLocked",
            () => Commit(master, work => SaveSettings(work, new() { BaseCurrency = "EUR" })));
        Check($"{test} first durable post and company agree on VND",
            ReadCurrency() == "VND" && ReadOperationCurrency(master, postFirst) == "VND" &&
            CountLedger(master, product, originalUnit) == 1 && ReadBalance(product, originalUnit) == TestQuantity);

        var zero = Request(product, originalUnit, -TestQuantity);
        PostCommitted(zero);
        RequireZeroHistory($"{test} zero balance retains durable history", product, originalUnit);
        Reject($"{test} zero balance still freezes the company currency", "InventoryCurrencyLocked",
            () => Commit(master, work => SaveSettings(work, new() { BaseCurrency = "EUR" })));
        Reject("02C-DATE zero balance keeps the historical timezone frozen", "InventoryTimeZoneLocked",
            () => Commit(master, work => SaveSettings(work, new() { BusinessTimeZone = "UTC" })));
        RejectSql("02C-DATE direct SQL cannot bypass the historical timezone lock", 51051,
            () => Execute(master, "UPDATE dbo.CompanySettings SET BusinessTimeZone = 'UTC' WHERE Id = 1"));
        RejectSql($"{test} raw master update cannot bypass the company currency reference", 547,
            () => Execute(master, "UPDATE dbo.CompanySettings SET BaseCurrency = 'EUR' WHERE Id = 1"));
        Commit(master, work => SaveSettings(work, new()
        {
            BaseCurrency = "VND", BusinessTimeZone = "Asia/Ho_Chi_Minh", DisplayDecimals = 4
        }));
        Check($"{test} unchanged currency and display precision save without changing operation currencies",
            ReadCurrency() == "VND" && ReadOperationCurrency(master, postFirst) == "VND" &&
            ReadOperationCurrency(master, zero) == "VND" &&
            (short)Execute(master, "SELECT DisplayDecimals FROM dbo.CompanySettings WHERE Id = 1")! == 4);
        Check("02C-VAL currency and display edits preserve nonzero valued history after depletion",
            Equals(Execute(master, "SELECT ValueDelta FROM dbo.InventoryLedger WHERE OperationId = @id",
                ("@id", postFirst.OperationId)), 6.246912m) &&
            Equals(Execute(master, "SELECT ValueDelta FROM dbo.InventoryLedger WHERE OperationId = @id",
                ("@id", zero.OperationId)), -6.246912m) &&
            Equals(Execute(master, "SELECT InventoryValue FROM dbo.InventoryBalance WHERE ProductId = @product",
                ("@product", product)), 0m));
    }

    private void VerifyProductHistory(ProductHistoryCase rule)
    {
        var test = $"02A-HIST {rule.Field}";
        var edited = CreateProduct(master, $"HIST-{rule.Field}-EDIT", originalUnit, groupId);
        var outdatedPost = Request(edited, originalUnit);
        using (var edit = BusinessUnitOfWork.Begin(master))
        {
            SaveProduct(edit, edited, rule.Change());
            RejectSql($"{test} posting waits behind a master edit", 1222,
                () => PostCommitted(outdatedPost));
            edit.Commit();
        }
        Reject($"{test} retry observes committed master change", rule.PostRejection,
            () => PostCommitted(outdatedPost));
        CheckNoPost($"{test} stale posting leaves no durable effects", outdatedPost, edited);
        CheckProduct($"{test} master-first edit is persisted", edited, rule.ChangedUnit, rule.ChangedPhysical);
        if (!rule.ChangedPhysical)
            Commit(master, work => SaveProduct(work, edited, rule.Restore()));
        PostCommitted(Request(edited, rule.ChangedUnit));
        Check($"{test} a valid post uses the committed master data",
            CountLedger(master, edited, rule.ChangedUnit) == 1 && ReadBalance(edited, rule.ChangedUnit) == TestQuantity);

        var product = CreateProduct(master, $"HIST-{rule.Field}-POST", originalUnit, groupId);
        var rolledBack = Request(product, originalUnit);
        using (var post = BusinessUnitOfWork.Begin(poster))
        {
            posting.Post(post, rolledBack);
            RejectSql($"{test} edit waits behind first posting that rolls back", 1222,
                () => Commit(master, work => SaveProduct(work, product, rule.Change())));
        }
        CheckNoPost($"{test} rollback removes first post and balance", rolledBack, product);
        Commit(master, work => SaveProduct(work, product, rule.Change()));
        CheckProduct($"{test} a master edit succeeds after first-post rollback", product,
            rule.ChangedUnit, rule.ChangedPhysical);
        Commit(master, work => SaveProduct(work, product, rule.Restore()));

        var firstPost = Request(product, originalUnit);
        using (var edit = BusinessUnitOfWork.Begin(master))
        {
            SaveProduct(edit, product, rule.Change());
            RejectSql($"{test} posting waits behind a master edit that rolls back", 1222,
                () => PostCommitted(firstPost));
        }
        CheckProduct($"{test} master edit rollback preserves posting eligibility", product, originalUnit, true);
        using (var post = BusinessUnitOfWork.Begin(poster))
        {
            posting.Post(post, firstPost);
            RejectSql($"{test} concurrent edit waits for first durable posting", 1222,
                () => Commit(master, work => SaveProduct(work, product, rule.Change())));
            post.Commit();
        }
        Reject($"{test} master retry cannot invalidate a committed first post", rule.EditRejection,
            () => Commit(master, work => SaveProduct(work, product, rule.Change())));
        CheckProduct($"{test} posting-first preserves both master attributes", product, originalUnit, true);
        Check($"{test} posting-first records the original unit and physical ledger eligibility",
            CountLedger(master, product, originalUnit) == 1 && ReadBalance(product, originalUnit) == TestQuantity);

        PostCommitted(Request(product, originalUnit, -TestQuantity));
        RequireZeroHistory($"{test} zero balance retains the original unit and ledger", product, originalUnit);
        Reject($"{test} zero balance still freezes the historical attribute", rule.EditRejection,
            () => Commit(master, work => SaveProduct(work, product, rule.Change())));
        RejectSql($"{test} raw master update cannot bypass the historical reference", 547, () =>
            Execute(master, rule.RawUpdate, ("@productId", product), ("@alternateUnit", alternateUnit)));
        Commit(master, work => SaveProduct(work, product, new()
        {
            BaseUnitMeasureId = originalUnit,
            Physical = true,
            Name = $"Saved historical {rule.Field}"
        }));
        CheckProduct($"{test} unchanged historical fields may save", product, originalUnit, true);
        Check($"{test} unrelated product name change is persisted",
            (string?)Execute(master, "SELECT Name FROM dbo.Product WHERE Id = @productId",
                ("@productId", product)) == $"Saved historical {rule.Field}");
    }

    private QuantityPost Request(int productId, int unitId, decimal quantity = TestQuantity, decimal? acquisitionCost = null) =>
        new(Guid.NewGuid(), "HistoricalInventoryContract", ++nextDocumentId, new DateOnly(2026, 12, 7),
            [WithZeroAcquisitionCost(new(1, warehouseId, productId, unitId, quantity, AcquisitionUnitCost: acquisitionCost))]);

    private void PostCommitted(QuantityPost request) => Commit(poster, work => posting.Post(work, request));

    private void SaveProduct(IUnitOfWork work, int productId, ProductRow changes) =>
        new ProductSaveHandler(context).UpdateAsync(work, new() { EntityId = productId, Entity = changes })
            .GetAwaiter().GetResult();

    private void SaveSettings(IUnitOfWork work, CompanySettingsRow changes) =>
        new CompanySettingsSaveHandler(context).UpdateAsync(work, new() { EntityId = 1, Entity = changes })
            .GetAwaiter().GetResult();

    private string? ReadCurrency() =>
        (string?)Execute(master, "SELECT BaseCurrency FROM dbo.CompanySettings WHERE Id = 1");

    private string? ReadTimeZone() =>
        (string?)Execute(master, "SELECT BusinessTimeZone FROM dbo.CompanySettings WHERE Id = 1");

    private static string? ReadOperationCurrency(IDbConnection connection, QuantityPost request) =>
        Execute(connection, "SELECT BaseCurrency FROM dbo.InventoryOperation WHERE OperationId = @operationId",
            ("@operationId", request.OperationId)) as string;

    private static int CountLedger(IDbConnection connection, int productId, int unitId) =>
        (int)Execute(connection, """
            SELECT COUNT(*) FROM dbo.InventoryLedger
            WHERE ProductId = @productId AND BaseUnitMeasureId = @unitId AND Physical = 1
            """, ("@productId", productId), ("@unitId", unitId))!;

    private decimal? ReadBalance(int productId, int unitId) => Balance(master, warehouseId, productId, unitId);

    private void CheckProduct(string test, int productId, int unitId, bool physical) =>
        Check(test, (int)Execute(master, """
            SELECT COUNT(*) FROM dbo.Product
            WHERE Id = @productId AND BaseUnitMeasureId = @unitId AND Physical = @physical
            """, ("@productId", productId), ("@unitId", unitId), ("@physical", physical))! == 1);

    private void CheckNoPost(string test, QuantityPost request, int productId) =>
        Check(test, (int)Execute(master, """
            SELECT (SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @operationId)
                 + (SELECT COUNT(*) FROM dbo.InventoryLedger WHERE ProductId = @productId)
                 + (SELECT COUNT(*) FROM dbo.InventoryBalance WHERE ProductId = @productId)
            """, ("@operationId", request.OperationId), ("@productId", productId))! == 0);

    private void RequireZeroHistory(string test, int productId, int unitId) =>
        Check(test, ReadBalance(productId, unitId) == 0m && CountLedger(master, productId, unitId) == 2 &&
            (decimal)Execute(master, "SELECT SUM(QuantityDelta) FROM dbo.InventoryLedger WHERE ProductId = @productId",
                ("@productId", productId))! == 0m);

    private static void Commit(IDbConnection connection, Action<IUnitOfWork> action)
    {
        using var work = BusinessUnitOfWork.Begin(connection);
        action(work);
        work.Commit();
    }

    private sealed record ProductHistoryCase(string Field, string EditRejection, string PostRejection,
        int ChangedUnit, bool ChangedPhysical, Func<ProductRow> Change, Func<ProductRow> Restore, string RawUpdate);

    private sealed record HistoryContext(IBehaviorProvider Behaviors, ITwoLevelCache Cache,
        ITextLocalizer Localizer, ClaimsPrincipal User) : IRequestContext
    {
        public IPermissionService Permissions { get; } = new HistoryPermissions();
    }

    private sealed class HistoryPermissions : IPermissionService
    {
        public bool HasPermission(string permission) =>
            permission is MasterDataPermissionKeys.Manage or SettingsPermissionKeys.Manage or WarehousePermissionKeys.Post;
    }
}
