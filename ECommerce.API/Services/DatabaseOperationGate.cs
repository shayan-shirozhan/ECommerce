namespace ECommerce.API.Services;

/// <summary>
/// A writer-preferring asynchronous reader/writer gate. Ordinary database operations may
/// overlap, while a reset is exclusive and prevents new operations from entering as soon
/// as it queues for the gate.
/// </summary>
public sealed class DatabaseOperationGate : IDatabaseOperationGate
{
    private readonly SemaphoreSlim _turnstile = new(1, 1);
    private readonly SemaphoreSlim _roomEmpty = new(1, 1);
    private readonly SemaphoreSlim _readerMutex = new(1, 1);
    private readonly SemaphoreSlim _resetMutex = new(1, 1);
    private int _activeReaders;
    private int _resetRecoveryRequired;

    public async ValueTask<IDisposable> EnterOperationAsync(
        CancellationToken cancellationToken = default)
    {
        await _turnstile.WaitAsync(cancellationToken);
        try
        {
            await _readerMutex.WaitAsync(cancellationToken);
            try
            {
                if (Volatile.Read(ref _resetRecoveryRequired) != 0)
                    throw new DatabaseResetRecoveryRequiredException();

                _activeReaders++;
                if (_activeReaders == 1)
                {
                    try
                    {
                        await _roomEmpty.WaitAsync(cancellationToken);
                    }
                    catch
                    {
                        _activeReaders--;
                        throw;
                    }
                }
            }
            finally
            {
                _readerMutex.Release();
            }
        }
        finally
        {
            _turnstile.Release();
        }

        return new Lease(ReleaseOperation);
    }

    public async ValueTask<IDisposable?> TryEnterResetAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_resetMutex.Wait(0))
            return null;

        var turnstileAcquired = false;
        try
        {
            await _turnstile.WaitAsync(cancellationToken);
            turnstileAcquired = true;
            await _roomEmpty.WaitAsync(cancellationToken);

            return new Lease(() =>
            {
                _roomEmpty.Release();
                _turnstile.Release();
                _resetMutex.Release();
            });
        }
        catch
        {
            if (turnstileAcquired)
                _turnstile.Release();

            _resetMutex.Release();
            throw;
        }
    }


    public void MarkResetFailed()
        => Volatile.Write(ref _resetRecoveryRequired, 1);

    public void MarkResetSucceeded()
        => Volatile.Write(ref _resetRecoveryRequired, 0);

    private void ReleaseOperation()
    {
        _readerMutex.Wait();
        try
        {
            _activeReaders--;
            if (_activeReaders == 0)
                _roomEmpty.Release();
        }
        finally
        {
            _readerMutex.Release();
        }
    }

    private sealed class Lease(Action release) : IDisposable
    {
        private Action? _release = release;

        public void Dispose()
        {
            Interlocked.Exchange(ref _release, null)?.Invoke();
        }
    }
}
