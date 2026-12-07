using System.Diagnostics;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using static InventoryFixture;

internal static class NegativeStockContracts
{
    public static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var warehouse = CreateWarehouse(observer, "Negative Stock Fixture");
        var otherWarehouse = CreateWarehouse(observer, "Negative Stock Fixture Other");
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Negative Stock Fixture');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('Negative Stock Fixture');")!;
        var product = CreateProduct(observer, "NEG-FIXTURE", unit, group);
        var ordinaryProduct = CreateProduct(observer, "NEG-INHERIT", unit, group);
        var managerId = CreateUser(observer, "negative-stock-manager");
        var operatorId = CreateUser(observer, "negative-stock-operator");
        AddGrant(observer, managerId, warehouse);
        AddGrant(observer, operatorId, warehouse);
        AddGrant(observer, operatorId, otherWarehouse);
        var manager = new NegativeStockPolicy(new InventoryFixtureContext(Principal(managerId), NegativeStockPolicy.ManagePermission));
        var operatorContext = new InventoryFixtureContext(Principal(operatorId), WarehousePermissionKeys.Post, NegativeStockPolicy.DepletePermission);
        var poster = new QuantityPosting(operatorContext);
        var ordinaryContext = new InventoryFixtureContext(Principal(operatorId), WarehousePermissionKeys.Post);
        var ordinaryPoster = new QuantityPosting(ordinaryContext);
        var documentDate = new DateOnly(2026, 12, 7);
        long document = 20000;

        QuantityPost Request(int targetWarehouse, int item, decimal quantity, string? reason = "Count correction", string type = "NegativeAdjustment") =>
            new(Guid.NewGuid(), type, ++document, documentDate,
                [WithZeroAcquisitionCost(new(1, targetWarehouse, item, unit, quantity))],
                NegativeAdjustmentReason: reason);

        QuantityPostResult Post(QuantityPosting posting, QuantityPost request)
        {
            using var connection = OpenConnection(connectionString);
            using var work = BusinessUnitOfWork.Begin(connection);
            var result = posting.Post(work, request);
            work.Commit();
            return result;
        }

        void Set(NegativeStockPolicy policy, int targetWarehouse, int? item, bool? allowed, string reason, bool commit = true)
        {
            using var connection = OpenConnection(connectionString);
            using var work = BusinessUnitOfWork.Begin(connection);
            policy.Set(work, targetWarehouse, item, allowed, reason);
            if (commit)
                work.Commit();
        }

        int Audits() => (int)Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryNegativePolicyAudit WHERE WarehouseId = @Warehouse;",
            ("@Warehouse", warehouse))!;

        void ExpectDenial(string assertion, QuantityPost request, string error = "InsufficientOnHand", QuantityPosting? posting = null)
        {
            Reject(assertion, error, () => Post(posting ?? poster, request));
            CheckAbsent(observer, request, assertion);
        }

        void SeedZeroBasis(int item)
        {
            Post(ordinaryPoster, Request(warehouse, item, 1m, reason: null, type: "GoodsReceive"));
            Post(ordinaryPoster, Request(warehouse, item, -1m, reason: null, type: "InventoryIssue"));
        }

        var initial = Request(warehouse, product, -1.25m, "  Count correction  ");
        ExpectDenial("02B-NEG-01 missing policy defaults to deny", initial);
        Reject("02B-NEG-01 policy management permission is separate", "AccessDenied", () =>
            Set(new NegativeStockPolicy(operatorContext), warehouse, null, true, "Unauthorized change"));
        Reject("02B-NEG-01 manager must have scope on target warehouse", "WarehouseScopeDenied", () =>
            Set(manager, otherWarehouse, null, true, "Unauthorized warehouse"));
        Reject("02B-NEG-01 whitespace audit reason is rejected", "InvalidNegativeStockReason", () =>
            Set(manager, warehouse, null, true, " \t "));
        Reject("02B-NEG-01 oversized audit reason is rejected", "InvalidNegativeStockReason", () =>
            Set(manager, warehouse, null, true, new string('a', 251)));
        Reject("02B-NEG-01 a product override requires an existing product", "InvalidNegativeStockProduct", () =>
            Set(manager, warehouse, int.MaxValue, true, "Invalid product"));
        Check("02B-NEG-01 rejected changes leave no audit", Audits() == 0);

        Set(manager, warehouse, null, true, "  Allow initial corrections  ");
        Set(manager, warehouse, null, true, "Repeated identical setting");
        Check("02B-NEG-02 only actual change is audited with normalized reason, actor and UTC time",
            Audits() == 1 && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryNegativePolicyAudit
                WHERE WarehouseId = @Warehouse AND ProductId IS NULL AND PreviousAllowNegative IS NULL AND AllowNegative = 1
                    AND ActorUserId = @Actor AND Reason = N'Allow initial corrections'
                    AND ChangedAtUtc BETWEEN DATEADD(minute, -5, SYSUTCDATETIME()) AND SYSUTCDATETIME();
                """, ("@Warehouse", warehouse), ("@Actor", managerId)) is 1);
        ExpectDenial("02B-NEG-02 ordinary Post does not authorize deficit creation", initial, "AccessDenied", ordinaryPoster);
        ExpectDenial("02B-NEG-02 a warehouse policy stays within its own warehouse", Request(otherWarehouse, product, -1m));
        ExpectDenial("02B-NEG-02 an outflow other than a negative adjustment cannot create a deficit",
            Request(warehouse, product, -1m, reason: null, type: "Transfer"));
        ExpectDenial("02B-NEG-02 negative adjustments require a nonblank reason",
            Request(warehouse, product, -1m, reason: null), "InvalidNegativeStockReason");

        Set(manager, warehouse, product, false, "Deny this product");
        ExpectDenial("02B-NEG-03 product denial overrides warehouse allowance", initial);
        var inherited = Request(warehouse, ordinaryProduct, -2m);
        SeedZeroBasis(ordinaryProduct);
        Post(poster, inherited);
        Check("02B-NEG-03 another product inherits the warehouse allowance", Balance(observer, warehouse, ordinaryProduct, unit) == -2m);
        Set(manager, warehouse, null, false, "Deny by warehouse");
        Set(manager, warehouse, product, true, "Allow this product only");
        SeedZeroBasis(product);
        Post(poster, initial);
        Check("02B-NEG-03 exact product allowance overrides warehouse denial with one recorded stock movement",
            Balance(observer, warehouse, product, unit) == -1.25m && LedgerRows(observer, initial) == 1);
        Check("02B-NEG-03 the stock operation stores the normalized adjustment reason",
            Execute(observer, "SELECT NegativeAdjustmentReason FROM dbo.InventoryOperation WHERE OperationId = @Operation;",
                ("@Operation", initial.OperationId)) is "Count correction");
        Check("02B-NEG-03 replay with an equivalent normalized reason keeps the original operation",
            Post(poster, initial with { NegativeAdjustmentReason = "Count correction" }).Replayed && LedgerRows(observer, initial) == 1);
        Reject("02B-NEG-03 replay with a changed reason conflicts", "InventoryReplayConflict", () =>
            Post(poster, initial with { NegativeAdjustmentReason = "A different correction" }));

        var auditBeforeRollback = Audits();
        Set(manager, warehouse, product, false, "Rollback pending change", commit: false);
        Check("02B-NEG-04 rolling back the unit of work discards both policy and audit writes",
            Audits() == auditBeforeRollback && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryNegativePolicy
                WHERE WarehouseId = @Warehouse AND ProductId = @Product AND AllowNegative = 1;
                """, ("@Warehouse", warehouse), ("@Product", product)) is 1);

        Execute(observer, """
            ALTER TABLE dbo.InventoryNegativePolicyAudit ADD CONSTRAINT CK_NegativeStockFixtureFault
                CHECK (Reason <> N'Fail the audit insert');
            """);
        try
        {
            using var writer = OpenConnection(connectionString);
            Execute(writer, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(writer);
            RejectSql("02B-NEG-04 forced audit insert rejection", 547, () =>
                manager.Set(work, warehouse, product, false, "Fail the audit insert"));
            Check("02B-NEG-04 caller remains able to commit after the failed audit",
                Execute(writer, "SELECT CAST(XACT_STATE() AS int);") is 1);
            work.Commit();
        }
        finally
        {
            Execute(observer, "ALTER TABLE dbo.InventoryNegativePolicyAudit DROP CONSTRAINT CK_NegativeStockFixtureFault;");
        }
        Check("02B-NEG-04 failed audit never commits its policy change or an audit row",
            Audits() == auditBeforeRollback && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryNegativePolicy
                WHERE WarehouseId = @Warehouse AND ProductId = @Product AND AllowNegative = 1;
                """, ("@Warehouse", warehouse), ("@Product", product)) is 1);

        using (var writer = OpenConnection(connectionString))
        using (var policyWork = BusinessUnitOfWork.Begin(writer))
        {
            manager.Set(policyWork, warehouse, product, null, "Inherit warehouse default");
            var attempted = Request(warehouse, product, -1m);
            var session = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var posting = Task.Run(() =>
            {
                using var connection = OpenConnection(connectionString);
                session.SetResult((int)Execute(connection, "SELECT CAST(@@SPID AS int);")!);
                using var work = BusinessUnitOfWork.Begin(connection);
                poster.Post(work, attempted);
                work.Commit();
            });
            var waiterId = session.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            var wait = Stopwatch.StartNew();
            var applicationWait = false;
            while (!posting.IsCompleted && wait.Elapsed < TimeSpan.FromSeconds(5))
            {
                applicationWait = Execute(observer, """
                    SELECT COUNT(*) FROM sys.dm_tran_locks
                    WHERE request_session_id = @Session AND resource_type = 'APPLICATION' AND request_status = 'WAIT';
                    """, ("@Session", waiterId)) is > 0;
                if (applicationWait)
                    break;
                Thread.Sleep(25);
            }
            policyWork.Commit();
            Reject("02B-NEG-05 blocked posting uses the committed inherited policy", "InsufficientOnHand", () =>
                posting.WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult());
            Check("02B-NEG-05 SQL observed the posting wait for the policy application lock", applicationWait);
            CheckAbsent(observer, attempted, "02B-NEG-05 rejected posting under the updated policy");
        }

        Check("02B-NEG-05 removing an override records its previous value and inheritance",
            Audits() == auditBeforeRollback + 1 && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryNegativePolicyAudit WHERE WarehouseId = @Warehouse AND ProductId = @Product
                    AND PreviousAllowNegative = 1 AND AllowNegative IS NULL AND Reason = N'Inherit warehouse default';
                """, ("@Warehouse", warehouse), ("@Product", product)) is 1);
        var receipt = Request(warehouse, product, 0.25m, reason: null, type: "GoodsReceive");
        Post(ordinaryPoster, receipt);
        Check("02B-NEG-06 a receipt can reduce an existing deficit despite the current denial",
            Balance(observer, warehouse, product, unit) == -1m);
        Post(ordinaryPoster, Request(warehouse, product, 1m, reason: null, type: "GoodsReceive"));
        Check("02B-NEG-06 a receipt can clear the remaining deficit", Balance(observer, warehouse, product, unit) == 0m);
        ExpectDenial("02B-NEG-06 current denial prevents a new deficit after reaching zero",
            Request(warehouse, product, -0.000001m));

        const decimal largestQuantity = 9999999999999.999999m;
        var limitProduct = CreateProduct(observer, "NEG-LIMIT", unit, group);
        Set(manager, warehouse, limitProduct, true, "Allow precision fixture");
        var lowerBound = Request(warehouse, limitProduct, -largestQuantity);
        SeedZeroBasis(limitProduct);
        Post(poster, lowerBound);
        Check("02B-NEG-07 the exact signed quantity lower bound is persisted",
            Balance(observer, warehouse, limitProduct, unit) == -largestQuantity &&
            LedgerDelta(observer, lowerBound, 1, warehouse, limitProduct, unit) == -largestQuantity);
        ExpectDenial("02B-NEG-07 going one millionth below the signed lower bound fails",
            Request(warehouse, limitProduct, -0.000001m), "InventoryQuantityOverflow");
        Check("02B-NEG-07 signed overflow leaves the prior balance intact",
            Balance(observer, warehouse, limitProduct, unit) == -largestQuantity);
    }
}
