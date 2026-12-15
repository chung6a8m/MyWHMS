using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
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

    // New PG03A primitive only; existing inventory consumers are not admitted
    // on PostgreSQL yet. Never start, commit or dispose the caller's transaction.
    internal static async Task AcquirePostgresAsync(IUnitOfWork owner, string resource,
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
                primary.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] = true;
                BusinessUnitOfWork.RequireOwnerRollback(owner, primary);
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
                    primary.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] = true;
                    BusinessUnitOfWork.RequireOwnerRollback(owner, primary);
                }
            }
            else
            {
                // Savepoint establishment did not return successfully. Its state
                // cannot be assumed; propagate and require owner rollback.
                primary.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] = true;
                BusinessUnitOfWork.RequireOwnerRollback(owner, primary);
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
