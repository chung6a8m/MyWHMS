using System.Data;

namespace MyWHMS.Administration;

/// <summary>Serializes PostgreSQL permission-set replacement within its native request transaction.</summary>
internal static class PermissionUpdateLock
{
    public static void User(IUnitOfWork uow, int userId) => Acquire(uow, userId,
        "SELECT \"UserId\" FROM dbo.\"Users\" WHERE \"UserId\" = @ownerId FOR UPDATE");

    public static void Role(IUnitOfWork uow, int roleId) => Acquire(uow, roleId,
        "SELECT \"RoleId\" FROM dbo.\"Roles\" WHERE \"RoleId\" = @ownerId FOR UPDATE");

    private static void Acquire(IUnitOfWork uow, int ownerId, string sql)
    {
        var connection = uow.Connection;
        if (connection.GetDialect().ServerType != "Postgres")
            return;

        var transaction = connection.GetCurrentActualTransaction();
        if (!uow.HasStartedTransaction || connection.State != ConnectionState.Open || transaction?.Connection is null)
            throw new InvalidOperationException("PostgreSQL permission replacement requires an active native transaction.");
        if (transaction.IsolationLevel != IsolationLevel.ReadCommitted)
            throw new NotSupportedException("PostgreSQL permission replacement requires ReadCommitted isolation.");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "ownerId";
        parameter.DbType = DbType.Int32;
        parameter.Value = ownerId;
        command.Parameters.Add(parameter);
        // A missing parent preserves native empty/no-op and FK failure behavior.
        // GetExisting must be a later statement so ReadCommitted sees the preceding writer's commit.
        command.ExecuteScalar();
    }
}
