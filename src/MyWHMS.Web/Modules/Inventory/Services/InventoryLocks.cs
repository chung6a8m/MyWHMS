using System.Data;

namespace MyWHMS.Inventory;

internal static class InventoryLocks
{
    internal static void Acquire(IDbConnection connection, string resource, ITextLocalizer? localizer = null, bool shared = false)
    {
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
