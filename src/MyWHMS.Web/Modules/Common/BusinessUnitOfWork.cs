using System.Data;
using Serenity.Data;

namespace MyWHMS.Common;

/// <summary>A Serenity unit of work bound to the provider transaction it started.</summary>
public sealed class BusinessUnitOfWork : IUnitOfWork, IDisposable, IAsyncDisposable
{
    private readonly UnitOfWork inner;
    private readonly IDbTransaction transaction;

    // Called only when the native unit of work has just been created, before it is handed to a handler.
    internal BusinessUnitOfWork(UnitOfWork inner)
    {
        this.inner = inner;
        Connection = inner.Connection.EnsureOpen();
        var current = Connection.GetCurrentActualTransaction();
        if (!inner.HasStartedTransaction || current?.Connection is null)
            throw new InvalidOperationException("A business unit of work requires an active Serenity transaction.");

        transaction = current;
    }

    /// <summary>Starts a unit of work on the caller's wrapped Serenity connection.</summary>
    public static BusinessUnitOfWork Begin(IDbConnection connection, IsolationLevel isolationLevel = IsolationLevel.Unspecified)
    {
        var inner = new UnitOfWork(connection, isolationLevel);
        try
        {
            return new BusinessUnitOfWork(inner);
        }
        catch
        {
            inner.Dispose();
            throw;
        }
    }

    internal static IDbConnection RequireActiveConnection(IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        if (unitOfWork is not BusinessUnitOfWork bound ||
            bound.Connection.State != ConnectionState.Open ||
            bound.transaction.Connection is null ||
            !ReferenceEquals(bound.transaction, bound.Connection.GetCurrentActualTransaction()))
            throw new InvalidOperationException("This operation requires the active transaction of a business unit of work.");

        return bound.Connection;
    }

    public IDbConnection Connection { get; }
    public bool HasStartedTransaction => inner.HasStartedTransaction;

    public event Action OnCommit
    {
        add => inner.OnCommit += value;
        remove => inner.OnCommit -= value;
    }

    public event Action OnRollback
    {
        add => inner.OnRollback += value;
        remove => inner.OnRollback -= value;
    }

    public void Commit() => inner.Commit();
    public Task CommitAsync(CancellationToken cancellationToken = default) => inner.CommitAsync(cancellationToken);
    public void Dispose() => inner.Dispose();
    public ValueTask DisposeAsync() => inner.DisposeAsync();
}
