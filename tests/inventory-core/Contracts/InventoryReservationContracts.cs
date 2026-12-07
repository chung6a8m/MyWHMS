using System.Data;
using System.Diagnostics;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal static class InventoryReservationContracts
{
    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var first = CreateWarehouse(observer, "Reservation fixture warehouse A");
        var second = CreateWarehouse(observer, "Reservation fixture warehouse B");
        var userId = CreateUser(observer, "reservation-fixture");
        AddGrant(observer, userId, first);
        AddGrant(observer, userId, second);
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Reservation fixture base');")!;
        var otherUnit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Reservation fixture alternate');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('Reservation fixture products');")!;
        var product = CreateProduct(observer, "RESERVATION-STOCK", unit, group);
        var otherProduct = CreateProduct(observer, "RESERVATION-MISMATCH", unit, group);
        var raceProduct = CreateProduct(observer, "RESERVATION-RACE", unit, group);
        var unstocked = CreateProduct(observer, "RESERVATION-NO-BALANCE", unit, group);
        var nonPhysical = CreateProduct(observer, "RESERVATION-NONPHYSICAL", unit, group, physical: false);
        var context = new InventoryFixtureContext(Principal(userId), WarehousePermissionKeys.Confirm,
            WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Close, WarehousePermissionKeys.Post);
        var reservations = new InventoryReservations(context);
        var posting = new QuantityPosting(context);
        var documentId = 4000L;

        var inventory = Request("ReservationFixtureReceipt", new(1, first, product, unit, 10.000005m),
            new(2, second, product, unit, 4.000001m), new(3, first, otherProduct, unit, 3m),
            new(4, first, raceProduct, unit, 10m));
        Commit(work => posting.Post(work, inventory));
        var ledgerBefore = CountFixtureLedger();
        ReservationLine[] lines =
        [
            new(1, first, product, unit, 3.000002m),
            new(2, first, product, unit, 1.000001m),
            new(3, second, product, unit, 2.000001m)
        ];

        Reject("02B-RES-01 all-or-nothing confirmation", "InsufficientAvailableStock",
            () => Confirm(2001, lines[0], lines[2] with { Quantity = 4.000002m }));
        Check("02B-RES-01 rejected confirmation creates neither an order nor allocations",
            CountOrder(2001) == 0 && CountAllocations(2001) == 0);
        CheckStock(first, product, 10.000005m, 0m, "02B-RES-01 rejected confirmation");
        CheckStock(second, product, 4.000001m, 0m, "02B-RES-01 rejected confirmation");
        Reject("02B-RES-01 unstocked product cannot reserve", "InsufficientAvailableStock",
            () => Confirm(2001, new ReservationLine(1, first, unstocked, unit, 0.000001m)));
        Reject("02B-RES-01 reservation requires current base unit", "InventoryBaseUnitMismatch",
            () => Confirm(2001, lines[0] with { BaseUnitMeasureId = otherUnit }));
        Reject("02B-RES-01 reservation requires physical product", "ProductNotPhysical",
            () => Confirm(2001, lines[0] with { ProductId = nonPhysical }));
        Reject("02B-RES-01 reservation rejects excess fractional precision", "InvalidReservation",
            () => Confirm(2001, lines[0] with { Quantity = 1.0000001m }));
        Reject("02B-RES-01 reservation rejects duplicate lines", "InvalidReservation",
            () => Confirm(2001, lines[0], lines[0]));

        using (var work = BusinessUnitOfWork.Begin(observer))
            Check("02B-RES-02 confirmation stages without committing", !reservations.Confirm(work, 2002, lines).Replayed);
        Check("02B-RES-02 caller rollback removes the order and allocations",
            CountOrder(2002) == 0 && CountAllocations(2002) == 0);
        CheckStock(first, product, 10.000005m, 0m, "02B-RES-02 rolled-back confirmation");
        CheckStock(second, product, 4.000001m, 0m, "02B-RES-02 rolled-back confirmation");
        Check("02B-RES-02 retry after rollback commits one order", !Confirm(2002, lines).Replayed);
        Check("02B-RES-02 equivalent reorder replays", Confirm(2002, lines.Reverse().ToArray()).Replayed);
        Reject("02B-RES-02 conflicting confirm replay", "InventoryReservationConflict",
            () => Confirm(2002, lines[0] with { Quantity = 2m }, lines[1], lines[2]));
        Check("02B-RES-02 confirmation saves line-level exact original and remaining quantities",
            CountAllocations(2002) == 3 && AllocationMatches(2002, lines[0], 3.000002m, 0m) &&
            AllocationMatches(2002, lines[1], 1.000001m, 0m) && AllocationMatches(2002, lines[2], 2.000001m, 0m));
        CheckStock(first, product, 10.000005m, 4.000003m, "02B-RES-02 duplicate and replay");
        CheckStock(second, product, 4.000001m, 2.000001m, "02B-RES-02 duplicate and replay");
        Check("02B-RES-02 confirmation writes no physical stock ledger", CountFixtureLedger() == ledgerBefore);

        var noPermission = new InventoryReservations(new InventoryFixtureContext(Principal(userId), WarehousePermissionKeys.View));
        Reject("02B-SEC confirmation requires Warehouse:Confirm", "AccessDenied",
            () => Commit(work => noPermission.Confirm(work, 2003, lines)));
        Reject("02B-SEC replay requires Warehouse:Confirm", "AccessDenied",
            () => Commit(work => noPermission.Confirm(work, 2002, lines)));
        Reject("02B-SEC cancellation requires Warehouse:Cancel", "AccessDenied",
            () => Commit(work => noPermission.Release(work, 2002, ReservationRelease.Cancel)));
        Reject("02B-SEC closure requires Warehouse:Close", "AccessDenied",
            () => Commit(work => noPermission.Release(work, 2002, ReservationRelease.Close)));
        var firstOnlyId = CreateUser(observer, "reservation-fixture-first-only");
        AddGrant(observer, firstOnlyId, first);
        var firstOnly = new InventoryReservations(new InventoryFixtureContext(Principal(firstOnlyId),
            WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Close));
        Reject("02B-SEC all warehouses must be granted for confirmation", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Confirm(work, 2003, lines)));
        Reject("02B-SEC changed replay requires scope over stored warehouse even when omitted from input", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Confirm(work, 2002, lines[..2])));
        Reject("02B-SEC cancellation derives scope from stored allocations", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Release(work, 2002, ReservationRelease.Cancel)));
        Reject("02B-SEC closure derives scope from stored allocations", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Release(work, 2002, ReservationRelease.Close)));

        var partial = Request("Delivery", new QuantityMovement(1, first, product, unit, -1.000002m, new(2002, 1)));
        using (var work = BusinessUnitOfWork.Begin(observer))
            Check("02B-RES-03 delivery stages reserve consumption", !posting.Post(work, partial).Replayed);
        CheckAbsent(observer, partial, "02B-RES-03 caller rollback");
        Check("02B-RES-03 delivery rollback restores remaining allocation", AllocationMatches(2002, lines[0], 3.000002m, 0m));
        CheckStock(first, product, 10.000005m, 4.000003m, "02B-RES-03 delivery rollback");
        Check("02B-RES-03 same delivery retries after rollback and consumes once", !Commit(work => posting.Post(work, partial)).Replayed);
        Check("02B-RES-03 equivalent delivery replays", Commit(work => posting.Post(work, partial)).Replayed);
        Check("02B-RES-03 delivery records one physical movement and consumes only its own line",
            LedgerRows(observer, partial) == 1 &&
            LedgerDelta(observer, partial, 1, first, product, unit) == -1.000002m &&
            AllocationMatches(2002, lines[0], 2m, 0m) && AllocationMatches(2002, lines[1], 1.000001m, 0m));
        CheckStock(first, product, 9.000003m, 3.000001m, "02B-RES-03 partial delivery and replay");
        Reject("02B-RES-03 replay changes the reservation line", "InventoryReplayConflict",
            () => Commit(work => posting.Post(work, partial with
            {
                Movements = [partial.Movements[0] with { Reservation = new(2002, 2) }]
            })));
        Check("02B-RES-03 confirmation replay after shipment preserves consumption",
            Confirm(2002, lines).Replayed && AllocationMatches(2002, lines[0], 2m, 0m));

        RejectDelivery("02B-RES-04 overship", "InvalidReservationConsumption",
            new(1, first, product, unit, -2.000001m, new(2002, 1)));
        RejectDelivery("02B-RES-04 missing reservation line", "InvalidReservationConsumption",
            new(1, first, product, unit, -0.000001m, new(2002, 99)));
        RejectDelivery("02B-RES-04 wrong warehouse", "InvalidReservationConsumption",
            new(1, second, product, unit, -0.000001m, new(2002, 1)));
        RejectDelivery("02B-RES-04 wrong product", "InvalidReservationConsumption",
            new(1, first, otherProduct, unit, -0.000001m, new(2002, 1)));
        RejectDelivery("02B-RES-04 no reservation", "InvalidQuantityPost",
            new(1, first, product, unit, -0.000001m));
        RejectDelivery("02B-RES-04 positive quantity with reservation", "InvalidQuantityPost",
            new(1, first, product, unit, 0.000001m, new(2002, 1)));
        var unallocated = Request("ReservationFixtureAdjustment", new QuantityMovement(1, first, product, unit, -6.000003m));
        Reject("02B-RES-04 unallocated movement cannot use protected stock", "ReservedStockProtected",
            () => Commit(work => posting.Post(work, unallocated)));
        CheckAbsent(observer, unallocated, "02B-RES-04 rejected unallocated withdrawal");
        CheckStock(first, product, 9.000003m, 3.000001m, "02B-RES-04 invalid movements");

        using (var work = BusinessUnitOfWork.Begin(observer))
            Check("02B-RES-05 cancellation stages without committing", !reservations.Release(work, 2002, ReservationRelease.Cancel).Replayed);
        Check("02B-RES-05 rolled-back cancellation leaves the order active",
            ReadRelease(2002) is null && AllocationMatches(2002, lines[0], 2m, 0m));
        CheckStock(first, product, 9.000003m, 3.000001m, "02B-RES-05 rolled-back cancellation");
        Check("02B-RES-05 cancellation only releases the unconsumed remainder", !Release(2002, ReservationRelease.Cancel).Replayed &&
            ReadRelease(2002) == (byte)ReservationRelease.Cancel && AllocationMatches(2002, lines[0], 0m, 2m) &&
            AllocationMatches(2002, lines[1], 0m, 1.000001m) && AllocationMatches(2002, lines[2], 0m, 2.000001m));
        Check("02B-RES-05 repeat cancellation replays", Release(2002, ReservationRelease.Cancel).Replayed);
        Reject("02B-RES-05 conflicting release cannot replace saved disposition", "InventoryReservationConflict",
            () => Release(2002, ReservationRelease.Close));
        Check("02B-RES-05 confirmation replay cannot reopen a cancelled order",
            Confirm(2002, lines).Replayed && ReadRelease(2002) == (byte)ReservationRelease.Cancel);
        RejectDelivery("02B-RES-05 released allocation cannot ship", "InvalidReservationConsumption",
            new(1, first, product, unit, -0.000001m, new(2002, 1)));
        CheckStock(first, product, 9.000003m, 0m, "02B-RES-05 cancellation retries");
        CheckStock(second, product, 4.000001m, 0m, "02B-RES-05 cancellation retries");

        var toClose = new ReservationLine(1, second, product, unit, 1.000001m);
        Confirm(2004, toClose);
        Check("02B-RES-06 close releases allocation and persists the close disposition",
            !Release(2004, ReservationRelease.Close).Replayed && Release(2004, ReservationRelease.Close).Replayed &&
            ReadRelease(2004) == (byte)ReservationRelease.Close && AllocationMatches(2004, toClose, 0m, 1.000001m));
        CheckStock(second, product, 4.000001m, 0m, "02B-RES-06 close retries");
        Check("02B-RES-06 release writes no ledger rows", CountFixtureLedger() == ledgerBefore + 1);

        var winner = new ReservationLine(1, first, raceProduct, unit, 7m);
        var loser = winner with { Quantity = 4m };
        Check("02B-RES-07 waiting confirmation rechecks availability after the winner commits",
            Compete("02B-RES-07 competing confirmations",
                work => reservations.Confirm(work, 2005, [winner]),
                work => reservations.Confirm(work, 2006, [loser])) == "InsufficientAvailableStock");
        Check("02B-RES-07 loser leaves no order or allocations and the winner persists once",
            CountOrder(2005) == 1 && CountAllocations(2005) == 1 && CountOrder(2006) == 0 && CountAllocations(2006) == 0 &&
            AllocationMatches(2005, winner, 7m, 0m));
        CheckStock(first, raceProduct, 10m, 7m, "02B-RES-07 concurrent confirmation");

        var waitingDelivery = Request("Delivery", new QuantityMovement(1, first, raceProduct, unit, -1m, new(2005, 1)));
        Check("02B-RES-08 competing shipment observes the committed release",
            Compete("02B-RES-08 release versus shipment",
                work => reservations.Release(work, 2005, ReservationRelease.Cancel),
                work => posting.Post(work, waitingDelivery)) == "InvalidReservationConsumption");
        CheckAbsent(observer, waitingDelivery, "02B-RES-08 rejected shipment");
        CheckStock(first, raceProduct, 10m, 0m, "02B-RES-08 released reservation");
        Check("02B-RES-08 losing shipment leaves the full stock released", AllocationMatches(2005, winner, 0m, 7m));

        Confirm(2007, toClose);
        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @user AND WarehouseId = @warehouse;",
            ("@user", userId), ("@warehouse", second));
        Reject("02B-SEC revoked warehouse denies confirmation replay", "WarehouseScopeDenied", () => Confirm(2007, toClose));
        Reject("02B-SEC revoked warehouse denies release", "WarehouseScopeDenied", () => Release(2007, ReservationRelease.Close));
        Reject("02B-SEC revoked warehouse denies release replay", "WarehouseScopeDenied", () => Release(2004, ReservationRelease.Close));
        CheckStock(second, product, 4.000001m, 1.000001m, "02B-SEC denied release preserves allocation");
        Check("02B-RES independent SQL sum of active allocations matches every balance",
            Execute(observer, """
                WITH totals AS (
                    SELECT WarehouseId, ProductId, SUM(RemainingQuantity) AS Reserved
                    FROM dbo.InventoryReservation GROUP BY WarehouseId, ProductId
                )
                SELECT COUNT(*)
                FROM totals AS reservation
                FULL JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = reservation.WarehouseId
                    AND balance.ProductId = reservation.ProductId
                WHERE balance.ProductId IS NULL OR balance.ReservedQuantity <> COALESCE(reservation.Reserved, 0);
                """) is 0);

        ReservationResult Confirm(long orderId, params ReservationLine[] desired) =>
            Commit(work => reservations.Confirm(work, orderId, desired));

        ReservationResult Release(long orderId, ReservationRelease action) =>
            Commit(work => reservations.Release(work, orderId, action));

        T Commit<T>(Func<IUnitOfWork, T> action)
        {
            using var connection = OpenConnection(connectionString);
            using var work = BusinessUnitOfWork.Begin(connection);
            var result = action(work);
            work.Commit();
            return result;
        }

        QuantityPost Request(string type, params QuantityMovement[] movements) =>
            new(Guid.NewGuid(), type, ++documentId, new DateOnly(2026, 12, 7),
                movements.Select(WithZeroAcquisitionCost).ToArray());

        void RejectDelivery(string assertion, string code, QuantityMovement movement)
        {
            var request = Request("Delivery", movement);
            Reject(assertion, code, () => Commit(work => posting.Post(work, request)));
            CheckAbsent(observer, request, assertion);
        }

        int CountFixtureLedger() =>
            (int)Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger WHERE WarehouseId IN (@first, @second);
                """, ("@first", first), ("@second", second))!;

        int CountOrder(long orderId) =>
            (int)Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryReservationOrder WHERE OrderId = @orderId;",
                ("@orderId", orderId))!;

        int CountAllocations(long orderId) =>
            (int)Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryReservation WHERE OrderId = @orderId;",
                ("@orderId", orderId))!;

        byte? ReadRelease(long orderId) => Execute(observer,
            "SELECT ReleaseAction FROM dbo.InventoryReservationOrder WHERE OrderId = @orderId;", ("@orderId", orderId)) as byte?;

        bool AllocationMatches(long orderId, ReservationLine line, decimal remaining, decimal released) =>
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryReservation
                WHERE OrderId = @orderId AND LineId = @lineId AND WarehouseId = @warehouse
                    AND ProductId = @product AND BaseUnitMeasureId = @unit AND OriginalQuantity = @original
                    AND RemainingQuantity = @remaining AND ReleasedQuantity = @released;
                """, ("@orderId", orderId), ("@lineId", line.LineId), ("@warehouse", line.WarehouseId),
                ("@product", line.ProductId), ("@unit", line.BaseUnitMeasureId), ("@original", line.Quantity),
                ("@remaining", remaining), ("@released", released)) is 1;

        void CheckStock(int warehouse, int productId, decimal onHand, decimal reserved, string assertion) =>
            Check(assertion + " preserves exact stock and reservation totals", Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryBalance
                WHERE WarehouseId = @warehouse AND ProductId = @product AND BaseUnitMeasureId = @unit
                    AND OnHandQuantity = @onHand AND ReservedQuantity = @reserved;
                """, ("@warehouse", warehouse), ("@product", productId), ("@unit", unit),
                ("@onHand", onHand), ("@reserved", reserved)) is 1);

        string? Compete(string assertion, Action<IUnitOfWork> lead, Action<IUnitOfWork> compete)
        {
            using var writer = OpenConnection(connectionString);
            using var waiter = OpenConnection(connectionString);
            var writerId = (int)Execute(writer, "SELECT CAST(@@SPID AS int);")!;
            var waiterId = (int)Execute(waiter, "SELECT CAST(@@SPID AS int);")!;
            using var leading = BusinessUnitOfWork.Begin(writer);
            lead(leading);
            var pending = Task.Run(() =>
            {
                using var work = BusinessUnitOfWork.Begin(waiter);
                try
                {
                    compete(work);
                    work.Commit();
                    return (string?)null;
                }
                catch (ValidationError error)
                {
                    return error.ErrorCode;
                }
            });
            try
            {
                var deadline = Stopwatch.StartNew();
                var blocked = false;
                while (!pending.IsCompleted && deadline.Elapsed < TimeSpan.FromSeconds(5))
                {
                    blocked = Execute(observer, """
                        SELECT 1 FROM sys.dm_exec_requests
                        WHERE session_id = @waiter AND blocking_session_id = @writer AND LEFT(wait_type, 6) = 'LCK_M_';
                        """, ("@waiter", waiterId), ("@writer", writerId)) is 1;
                    if (blocked)
                        break;
                    Thread.Sleep(20);
                }
                Check(assertion + " blocks on the leading SQL transaction", blocked);
                leading.Commit();
            }
            catch
            {
                leading.Dispose();
                pending.GetAwaiter().GetResult();
                throw;
            }
            return pending.GetAwaiter().GetResult();
        }
    }
}
