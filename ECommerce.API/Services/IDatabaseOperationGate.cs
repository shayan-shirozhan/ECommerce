namespace ECommerce.API.Services;

/// <summary>
/// Coordinates database access across HTTP requests and hosted workers so a Development
/// database reset can wait for active operations and prevent new ones from starting.
/// </summary>
public interface IDatabaseOperationGate
{
    ValueTask<IDisposable> EnterOperationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Attempts to acquire the exclusive reset lease. Returns null when another reset is
    /// already running. The lease waits for all current database operations to finish.
    /// </summary>
    ValueTask<IDisposable?> TryEnterResetAsync(CancellationToken cancellationToken = default);

    void MarkResetFailed();

    void MarkResetSucceeded();
}
