namespace Unrolld.Api.Tests.Infrastructure;

public sealed class OperationBarrier
{
    private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task WaitForArrivalAsync() => _arrived.Task.WaitAsync(TimeSpan.FromSeconds(10));

    public void Release() => _released.TrySetResult();

    public async Task ArriveAndWaitAsync()
    {
        _arrived.TrySetResult();
        await _released.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
