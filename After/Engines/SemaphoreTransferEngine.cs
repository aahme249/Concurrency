namespace BankTransfer.After.Engines;

/// <summary>
/// Fix #3: SemaphoreSlim. Unlike `lock`/Monitor, a SemaphoreSlim can be awaited
/// (WaitAsync) without blocking a thread, which is the natural fit for async
/// transfer paths (e.g. an actual DB or network call between the check and the write).
/// Used here as a per-account binary semaphore (1,1) - functionally a mutex, but
/// async-compatible.
/// </summary>
public class SemaphoreTransferEngine
{
    private readonly TransferStats _stats;

    public SemaphoreTransferEngine(TransferStats stats) => _stats = stats;

    public async Task<TransferResult> TransferAsync(Account from, Account to, decimal amount)
    {
        var (first, second) = Bank.OrderForLocking(from, to);

        await first.Sem.WaitAsync();
        try
        {
            await second.Sem.WaitAsync();
            try
            {
                if (from.Balance < amount)
                {
                    var failed = new TransferResult(from.Id, to.Id, amount, TransferOutcome.InsufficientFunds);
                    _stats.RecordInsufficientFunds(failed);
                    return failed;
                }

                from.Balance -= amount;
                to.Balance += amount;

                var succeeded = new TransferResult(from.Id, to.Id, amount, TransferOutcome.Succeeded);
                _stats.RecordSuccess(succeeded);
                return succeeded;
            }
            finally
            {
                second.Sem.Release();
            }
        }
        finally
        {
            first.Sem.Release();
        }
    }
}
