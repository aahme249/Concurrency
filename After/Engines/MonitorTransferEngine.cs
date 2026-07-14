namespace BankTransfer.After.Engines;

/// <summary>
/// Fix #2: explicit Monitor.Enter/Exit - what `lock` desugars to. Written out longhand
/// here so it can do something `lock` cannot: acquire the second lock with a timeout
/// via Monitor.TryEnter and back off/retry instead of blocking forever. Lock ordering
/// (Bank.OrderForLocking) already rules out deadlock, so the retry path mainly exists
/// to demonstrate detecting and logging lock contention, not to break an actual deadlock.
/// </summary>
public class MonitorTransferEngine
{
    private static readonly TimeSpan SecondLockTimeout = TimeSpan.FromMilliseconds(50);
    private readonly TransferStats _stats;

    public MonitorTransferEngine(TransferStats stats) => _stats = stats;

    public TransferResult Transfer(Account from, Account to, decimal amount)
    {
        var (first, second) = Bank.OrderForLocking(from, to);

        bool firstLocked = false;
        bool secondLocked = false;
        try
        {
            Monitor.Enter(first.SyncRoot, ref firstLocked);

            while (!secondLocked)
            {
                Monitor.TryEnter(second.SyncRoot, SecondLockTimeout, ref secondLocked);
                if (!secondLocked)
                {
                    _stats.RecordLockContention();
                }
            }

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
            if (secondLocked) Monitor.Exit(second.SyncRoot);
            if (firstLocked) Monitor.Exit(first.SyncRoot);
        }
    }
}
