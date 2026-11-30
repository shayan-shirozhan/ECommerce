namespace ECommerce.API.Services;

/// <summary>
/// Preserves the existing request and worker behavior when the Development-only reset
/// feature is disabled. No shared synchronization is introduced in Demo or Production.
/// </summary>
public sealed class NoOpDatabaseOperationGate : IDatabaseOperationGate
{
    private static readonly IDisposable EmptyLease = new NoOpLease();

    public ValueTask<IDisposable> EnterOperationAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(EmptyLease);
    }

    public ValueTask<IDisposable?> TryEnterResetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<IDisposable?>(null);
    }

    public void MarkResetFailed()
    {
    }

    public void MarkResetSucceeded()
    {
    }

    private sealed class NoOpLease : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
