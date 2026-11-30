using ECommerce.API.Services;

namespace ECommerce.Tests.API.Services;

public sealed class DatabaseOperationGateTests
{
    [Test]
    public async Task Reset_lease_should_be_exclusive_and_reject_a_second_reset()
    {
        var gate = new DatabaseOperationGate();

        using var resetLease = await gate.TryEnterResetAsync();
        Assert.That(resetLease, Is.Not.Null);

        var secondResetLease = await gate.TryEnterResetAsync();
        Assert.That(secondResetLease, Is.Null);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        Assert.CatchAsync<OperationCanceledException>(async () =>
        {
            using var operationLease = await gate.EnterOperationAsync(cancellation.Token);
        });

        resetLease!.Dispose();

        using var operationLease = await gate.EnterOperationAsync();
        Assert.That(operationLease, Is.Not.Null);
    }

    [Test]
    public async Task Reset_should_wait_until_active_database_operations_finish()
    {
        var gate = new DatabaseOperationGate();
        var activeOperation = await gate.EnterOperationAsync();
        var secondActiveOperation = await gate.EnterOperationAsync();
        var resetTask = gate.TryEnterResetAsync().AsTask();

        try
        {
            await Task.Delay(50);
            Assert.That(resetTask.IsCompleted, Is.False);
        }
        finally
        {
            activeOperation.Dispose();
            secondActiveOperation.Dispose();
        }

        using var resetLease = await resetTask.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.That(resetLease, Is.Not.Null);
    }

    [Test]
    public async Task Cancelled_reset_wait_should_release_the_gate_for_a_later_reset()
    {
        var gate = new DatabaseOperationGate();
        var activeOperation = await gate.EnterOperationAsync();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        Assert.CatchAsync<OperationCanceledException>(async () =>
        {
            await gate.TryEnterResetAsync(cancellation.Token);
        });

        activeOperation.Dispose();

        using var resetLease = await gate.TryEnterResetAsync();
        Assert.That(resetLease, Is.Not.Null);
    }

    [Test]
    public async Task Failed_reset_should_block_database_operations_until_a_successful_retry()
    {
        var gate = new DatabaseOperationGate();
        gate.MarkResetFailed();

        Assert.ThrowsAsync<DatabaseResetRecoveryRequiredException>(async () =>
        {
            using var operationLease = await gate.EnterOperationAsync();
        });

        using (var resetLease = await gate.TryEnterResetAsync())
        {
            Assert.That(resetLease, Is.Not.Null);
            gate.MarkResetSucceeded();
        }

        using var recoveredOperationLease = await gate.EnterOperationAsync();
        Assert.That(recoveredOperationLease, Is.Not.Null);
    }
}
