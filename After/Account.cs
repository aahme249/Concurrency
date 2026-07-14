namespace BankTransfer.After;

/// <summary>
/// Same shape as Before.Account, but exposes the synchronization primitives each
/// fixed engine needs. Decimal has no atomic Interlocked operations (Interlocked only
/// covers int/long/IntPtr/object refs and Exchange/CompareExchange for float/double),
/// so the balance itself must be protected by a lock/monitor/semaphore - not by
/// Interlocked. Interlocked is used elsewhere in this project for plain counters
/// (see TransferStats.cs).
/// </summary>
public class Account
{
    public int Id { get; }
    public decimal Balance;

    /// <summary>Backing object for `lock` and explicit Monitor.Enter/Exit.</summary>
    public readonly object SyncRoot = new();

    /// <summary>Async-friendly mutual exclusion for the SemaphoreSlim engine.</summary>
    public readonly SemaphoreSlim Sem = new(1, 1);

    public Account(int id, decimal balance)
    {
        Id = id;
        Balance = balance;
    }
}
