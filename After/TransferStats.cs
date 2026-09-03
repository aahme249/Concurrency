using System.Collections.Concurrent;

namespace BankTransfer.After;

/// <summary>
/// Atomic counters updated from many threads without ever taking a lock.
/// This is the right job for Interlocked: plain integer counters, not the
/// decimal account balances (see Account.cs for why).
/// </summary>
public class TransferStats
{
    private long _succeeded;
    private long _insufficientFunds;
    private long _lockContentions;

    /// <summary>Thread-safe audit trail. Concurrent collections make it safe for many
    /// threads to append results simultaneously without any manual locking.</summary>
    public ConcurrentQueue<TransferResult> AuditLog { get; } = new();

    public void RecordSuccess(TransferResult result)
    {
        Interlocked.Increment(ref _succeeded);
        AuditLog.Enqueue(result);
    }

    public void RecordInsufficientFunds(TransferResult result)
    {
        Interlocked.Increment(ref _insufficientFunds);
        AuditLog.Enqueue(result);
    }

    public void RecordLockContention() => Interlocked.Increment(ref _lockContentions);

    public long Succeeded => Interlocked.Read(ref _succeeded);
    public long InsufficientFunds => Interlocked.Read(ref _insufficientFunds);
    public long LockContentions => Interlocked.Read(ref _lockContentions);
}
