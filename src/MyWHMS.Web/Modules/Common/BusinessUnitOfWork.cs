using System.Data;
using Serenity.Data;

namespace MyWHMS.Common;

/// <summary>A Serenity unit of work bound to the provider transaction it started.</summary>
public sealed class BusinessUnitOfWork : IUnitOfWork, IDisposable, IAsyncDisposable
{
    private readonly UnitOfWork inner;
    private readonly IDbTransaction transaction;
    private bool completed;
    private Exception? rollbackRequiredFailure;

    // Called only when the native unit of work has just been created, before it is handed to a handler.
    internal BusinessUnitOfWork(UnitOfWork inner)
    {
        this.inner = inner;
        Connection = inner.Connection.EnsureOpen();
        var current = Connection.GetCurrentActualTransaction();
        if (!inner.HasStartedTransaction || current?.Connection is null)
            throw new InvalidOperationException("A business unit of work requires an active Serenity transaction.");

        transaction = current;
        // Native endpoints complete the inner owner directly. Record its lifetime before
        // any consumer callback can start a successor that reuses the provider transaction.
        inner.OnCommit += MarkCompleted;
        inner.OnRollback += MarkCompleted;
    }

    private void MarkCompleted() => completed = true;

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
            bound.completed ||
            bound.Connection.State != ConnectionState.Open ||
            bound.transaction.Connection is null ||
            !ReferenceEquals(bound.transaction, bound.Connection.GetCurrentActualTransaction()))
            throw new InvalidOperationException("This operation requires the active transaction of a business unit of work.");

        bound.ThrowIfRollbackRequired();
        return bound.Connection;
    }

    // Only a creation-bound, validated business owner may be marked by a
    // provider primitive. This latch belongs to the wrapper lifetime, not to
    // the provider transaction object (which Npgsql can reuse).
    internal static void RequireOwnerRollback(IUnitOfWork owner, Exception primary)
    {
        if (owner is not BusinessUnitOfWork bound)
            throw new InvalidOperationException("Rollback disposition requires a bound business owner.");
        bound.rollbackRequiredFailure ??= primary;
    }

    internal Exception? RollbackRequiredFailure => rollbackRequiredFailure;

    private void ThrowIfRollbackRequired()
    {
        if (rollbackRequiredFailure is { } failure)
            throw new InvalidOperationException("The business transaction requires owner rollback.", failure);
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

    public void Commit()
    {
        ThrowIfRollbackRequired();
        inner.Commit();
    }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRollbackRequired();
        return inner.CommitAsync(cancellationToken);
    }
    public void Dispose() => inner.Dispose();
    public ValueTask DisposeAsync() => inner.DisposeAsync();
}
