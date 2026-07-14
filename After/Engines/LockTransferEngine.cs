namespace BankTransfer.After.Engines;

/// <summary>
/// Fix #1: the `lock` statement. `lock (x) { body }` is compiler sugar for
/// Monitor.Enter(x) / try { body } finally { Monitor.Exit(x) } - see
/// MonitorTransferEngine for the explicit, unsugared version of the same idea.
/// </summary>
public class LockTransferEngine
{
    private readonly TransferStats _stats;

    public LockTransferEngine(TransferStats stats) => _stats = stats;

    public TransferResult Transfer(Account from, Account to, decimal amount)
    {
        var (first, second) = Bank.OrderForLocking(from, to);

        lock (first.SyncRoot)
        {
            lock (second.SyncRoot)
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
        }
    }
}
