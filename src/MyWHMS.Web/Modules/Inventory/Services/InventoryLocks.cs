using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
using System.Runtime.CompilerServices;
using System.Text;
using MyWHMS.Common;
using Npgsql;
using NpgsqlTypes;

namespace MyWHMS.Inventory;

internal static class InventoryLocks
{
    internal static void Acquire(IDbConnection connection, string resource, ITextLocalizer? localizer = null, bool shared = false)
    {
        // Existing connection-only consumers are SQL Server only. A PostgreSQL
        // connection must never be implicitly promoted into a caller-owned UOW.
        if (connection.GetDialect().ServerType != "SqlServer" ||
            connection.GetCurrentActualTransaction() is NpgsqlTransaction)
            throw new NotSupportedException("Connection-only inventory locks require SQL Server.");

        const string sql = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = @mode,
                @LockOwner = 'Transaction', @LockTimeout = 10000;
            SELECT @result;
            """;
        var mode = shared ? "Shared" : "Exclusive";
        if (connection.Query<int>(sql, new { resource, mode }).Single() < 0)
            throw new ValidationError(nameof(InventoryTexts.InventoryBusy), InventoryTexts.InventoryBusy.ToString(localizer));
    }

    // Keep the source resource spelling exact. Callers must establish canonical
    // business identity before this boundary; do not normalize or fold case here.
    internal static long CanonicalPostgresKey(string resource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);
        return BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(
            new UTF8Encoding(false, true).GetBytes("MyWHMS.InventoryLock/v1\0" + resource)));
    }

    // Canonical source-domain formatting; the generic encoder still accepts
    // exact synthetic strings for independent byte-vector testing.
    internal static string PostgresBalanceResource(int warehouseId, int productId)
    {
        if (warehouseId <= 0 || productId <= 0)
            throw new ArgumentOutOfRangeException(nameof(warehouseId), "Balance identities must be positive.");
        return FormattableString.Invariant($"Inventory:Balance:{warehouseId}:{productId}");
    }

    internal static string PostgresOperationResource(Guid operationId)
    {
        if (operationId == Guid.Empty) throw new ArgumentException("Operation identity is required.", nameof(operationId));
        return $"Inventory:Operation:{operationId:D}";
    }

    internal static string PostgresDocumentResource(byte source, string documentType, long documentId)
    {
        if (source > 1 || documentId <= 0 || documentType is not { Length: > 0 and <= 40 } ||
            documentType.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not ('-' or '_')))
            throw new ArgumentException("Invalid posting resource identity.");
        return FormattableString.Invariant($"Inventory:Document:{source}:{documentType}:{documentId}");
    }

    private sealed class BalanceOrderState
    {
        internal bool Direct;
        internal bool Ordered;
        internal readonly SortedDictionary<(int WarehouseId, int ProductId), bool> Held = new();
    }

    private static readonly ConditionalWeakTable<BusinessUnitOfWork, BalanceOrderState> balanceOrders = new();

    internal static (int WarehouseId, int ProductId, bool Shared)[] PlanPostgresBalances(
        (int WarehouseId, int ProductId, bool Shared)[] requested)
    {
        ArgumentNullException.ThrowIfNull(requested);
        if (requested.Length == 0 || requested.Any(x => x.WarehouseId <= 0 || x.ProductId <= 0))
            throw new ArgumentException("A nonempty set of positive balance identities is required.", nameof(requested));
        // Numeric domain order, not lexical resource or signed hash order.
        // Resolve duplicate modes up front: exclusive dominates shared.
        return requested.GroupBy(x => (x.WarehouseId, x.ProductId))
            .OrderBy(x => x.Key.WarehouseId).ThenBy(x => x.Key.ProductId)
            .Select(x => (x.Key.WarehouseId, x.Key.ProductId, Shared: x.All(y => y.Shared))).ToArray();
    }

    private static void MarkRollbackRequired(IUnitOfWork owner, Exception primary)
    {
        primary.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] = true;
        BusinessUnitOfWork.RequireOwnerRollback(owner, primary);
    }

    // Narrow PG03A balance order only. Unreviewed composed workflow order
    // across other domains remains blocked. No SQL Server consumer changes.
    internal static async Task AcquirePostgresBalancesAsync(IUnitOfWork owner,
        (int WarehouseId, int ProductId, bool Shared)[] requested, CancellationToken cancellationToken)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(owner);
        if (connection.GetDialect().ServerType != "Postgres" ||
            connection.GetCurrentActualTransaction() is not NpgsqlTransaction transaction ||
            transaction.Connection is not { } actual ||
            transaction.IsolationLevel != IsolationLevel.ReadCommitted)
            throw new NotSupportedException("Ordered balance locks require a live PostgreSQL ReadCommitted owner.");
        var plan = PlanPostgresBalances(requested);
        cancellationToken.ThrowIfCancellationRequested();
        var state = balanceOrders.GetValue((BusinessUnitOfWork)owner, static _ => new BalanceOrderState());
        if (state.Direct)
            throw new InvalidOperationException("Do not mix direct and ordered balance acquisitions in one owner.");

        // Prevalidate the entire nested request before taking any new lock.
        foreach (var item in plan)
        {
            var key = (item.WarehouseId, item.ProductId);
            if (state.Held.TryGetValue(key, out var shared))
            {
                if (shared && !item.Shared)
                    throw new InvalidOperationException("Do not upgrade a held shared balance lock.");
            }
            else if (state.Held.Count != 0 && key.CompareTo(state.Held.Last().Key) < 0)
                throw new InvalidOperationException("Nested balance lock order would acquire a new earlier key.");
        }

        // A caller rollback-to-savepoint can release a previously acquired
        // xact lock. Never silently trust the in-memory order state or
        // reacquire a missing earlier key. Task 3 owns full savepoint semantics.
        foreach (var held in state.Held)
        {
            try
            {
                await using var command = new NpgsqlCommand("""
                    SELECT EXISTS (SELECT 1 FROM pg_locks
                        WHERE pid = pg_backend_pid() AND locktype = 'advisory' AND granted AND objsubid = 1
                        AND mode = @mode AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                        AND classid::bigint = ((CAST(@key AS bigint) >> 32) & 4294967295)
                        AND objid::bigint = (CAST(@key AS bigint) & 4294967295))
                    """, actual, transaction) { CommandTimeout = 15 };
                command.Parameters.Add(new NpgsqlParameter("key", NpgsqlDbType.Bigint)
                { Value = CanonicalPostgresKey(PostgresBalanceResource(held.Key.WarehouseId, held.Key.ProductId)) });
                command.Parameters.Add(new NpgsqlParameter("mode", NpgsqlDbType.Text)
                { Value = held.Value ? "ShareLock" : "ExclusiveLock" });
                if (await command.ExecuteScalarAsync(cancellationToken) is not true)
                    throw new InvalidOperationException("A previously ordered balance lock was released; owner rollback is required.");
            }
            catch (Exception primary)
            {
                MarkRollbackRequired(owner, primary);
                throw;
            }
        }

        state.Ordered = true;
        var acquiredAny = false;
        try
        {
            foreach (var item in plan)
            {
                var key = (item.WarehouseId, item.ProductId);
                if (state.Held.ContainsKey(key)) continue;
                await AcquirePostgresCoreAsync(owner, PostgresBalanceResource(item.WarehouseId, item.ProductId),
                    item.Shared, cancellationToken);
                acquiredAny = true;
                state.Held.Add(key, item.Shared);
            }
        }
        catch (Exception primary)
        {
            // A recovered failure of a later lock is not an atomic success
            // of the batch. Earlier new locks and caller work must roll back.
            if (acquiredAny) MarkRollbackRequired(owner, primary);
            throw;
        }
    }

    // New PG03A primitive only; existing inventory consumers are not admitted
    // on PostgreSQL yet. Never start, commit or dispose the caller's transaction.
    internal static async Task AcquirePostgresAsync(IUnitOfWork owner, string resource,
        bool shared, CancellationToken cancellationToken)
    {
        if (resource != null && resource.StartsWith("Inventory:Balance:", StringComparison.Ordinal))
        {
            _ = BusinessUnitOfWork.RequireActiveConnection(owner);
            var state = balanceOrders.GetValue((BusinessUnitOfWork)owner, static _ => new BalanceOrderState());
            if (state.Ordered)
                throw new InvalidOperationException("Do not mix direct and ordered balance acquisitions in one owner.");
            await AcquirePostgresCoreAsync(owner, resource, shared, cancellationToken);
            state.Direct = true;
        }
        else
            await AcquirePostgresCoreAsync(owner, resource, shared, cancellationToken);
    }

    private static async Task AcquirePostgresCoreAsync(IUnitOfWork owner, string resource,
        bool shared, CancellationToken cancellationToken)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(owner);
        if (connection.GetDialect().ServerType != "Postgres" ||
            connection.GetCurrentActualTransaction() is not NpgsqlTransaction transaction ||
            transaction.Connection is not { } actual)
            throw new NotSupportedException("PostgreSQL inventory locks require a matching active Npgsql transaction.");

        if (transaction.IsolationLevel != IsolationLevel.ReadCommitted)
            throw new NotSupportedException("PostgreSQL inventory locks require ReadCommitted isolation.");

        var key = CanonicalPostgresKey(resource);
        cancellationToken.ThrowIfCancellationRequested();

        // Use the exact captured native transaction, not a new connection.
        // Driver metadata alone does not establish server isolation.
        async Task<object?> Scalar(string sql, CancellationToken token, NpgsqlParameter? parameter = null)
        {
            await using var command = new NpgsqlCommand(sql, actual, transaction) { CommandTimeout = 15 };
            if (parameter != null)
                command.Parameters.Add(parameter);
            return await command.ExecuteScalarAsync(token);
        }

        // The preflight queries themselves can fail or be cancelled on the server
        // before the private savepoint exists. Without recovery proof, the caller
        // must roll back; preserve the original native exception.
        async Task<object?> PreflightScalar(string sql)
        {
            try
            {
                return await Scalar(sql, cancellationToken);
            }
            catch (Exception primary)
            {
                MarkRollbackRequired(owner, primary);
                throw;
            }
        }

        if (await PreflightScalar("SHOW transaction_isolation") is not string isolation ||
            isolation != "read committed")
            throw new NotSupportedException("PostgreSQL inventory locks require ReadCommitted server isolation.");

        var previous = await PreflightScalar("SHOW lock_timeout") as string ??
            throw new InvalidOperationException("Could not read the caller's lock_timeout.");

        // Private savepoint: on success RELEASE preserves the xact-level lock.
        // On SQL failure ROLLBACK TO restores the prior local setting, removes
        // only locks acquired after this savepoint and makes the owner usable
        // only if the complete recovery succeeds. Earlier caller work is untouched.
        var savepoint = "whms_lock_" + Guid.NewGuid().ToString("N");
        var established = false;
        try
        {
            await transaction.SaveAsync(savepoint, cancellationToken);
            established = true;
            await Scalar("SELECT set_config('lock_timeout', @timeout, true)", cancellationToken,
                new NpgsqlParameter("timeout", NpgsqlDbType.Text) { Value = "10s" });

            // Advisory functions return PostgreSQL void, not a business scalar.
            // Await command completion without materializing that return type.
            await using (var command = new NpgsqlCommand(shared ?
                "SELECT pg_advisory_xact_lock_shared(@key)" : "SELECT pg_advisory_xact_lock(@key)",
                actual, transaction) { CommandTimeout = 15 })
            {
                command.Parameters.Add(new NpgsqlParameter("key", NpgsqlDbType.Bigint) { Value = key });
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await Scalar("SELECT set_config('lock_timeout', @timeout, true)", cancellationToken,
                new NpgsqlParameter("timeout", NpgsqlDbType.Text) { Value = previous });
            await transaction.ReleaseAsync(savepoint, cancellationToken);
        }
        catch (Exception primary)
        {
            if (established)
            {
                try
                {
                    // Cancellation of the wait must not cancel rollback/release.
                    using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await transaction.RollbackAsync(savepoint, recovery.Token);
                    await transaction.ReleaseAsync(savepoint, recovery.Token);
                    if (await Scalar("SHOW lock_timeout", recovery.Token) is not string restored ||
                        restored != previous)
                        throw new InvalidOperationException("The caller's lock_timeout was not restored.");
                }
                catch (Exception secondary)
                {
                    // Retain the original native error. The owner must abort;
                    // no caller may continue or report success on this path.
                    primary.Data["MyWHMS.InventoryLock.RecoveryFailure"] = secondary;
                    MarkRollbackRequired(owner, primary);
                }
            }
            else
            {
                // Savepoint establishment did not return successfully. Its state
                // cannot be assumed; propagate and require owner rollback.
                MarkRollbackRequired(owner, primary);
            }
            throw;
        }
    }
}

internal static class InventoryWrites
{
    internal static void Atomic(IDbConnection connection, string savepoint, Action write)
    {
        connection.Execute($"SAVE TRANSACTION {savepoint};");
        try
        {
            write();
        }
        catch
        {
            // A committable caller transaction must not retain part of this write.
            // A doomed transaction can only be rolled back by its owner.
            if (connection.State == ConnectionState.Open && connection.GetCurrentActualTransaction()?.Connection is not null)
                connection.Execute($"IF XACT_STATE() = 1 ROLLBACK TRANSACTION {savepoint};");
            throw;
        }
    }
}
