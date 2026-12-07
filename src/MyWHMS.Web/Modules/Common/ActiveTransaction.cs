using System.Data;
using Serenity.Data;

namespace MyWHMS.Common;

internal static class ActiveTransaction
{
    /// <summary>Requires an active transaction on the dedicated connection for this unit of work.</summary>
    /// <remarks>Serenity exposes the connection's current transaction. Use one wrapped connection per active unit of work.</remarks>
    public static IDbConnection Require(IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);

        // Opening the wrapped connection starts a deferred Serenity unit of work.
        var connection = unitOfWork.Connection.EnsureOpen();
        if (!unitOfWork.HasStartedTransaction || connection.GetCurrentActualTransaction()?.Connection is null)
            throw new InvalidOperationException("This operation requires an active Serenity transaction.");

        return connection;
    }
}
