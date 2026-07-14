using System.Collections.Concurrent;

namespace BankTransfer.Before;

/// <summary>
/// Intentionally broken transfer engine. The account store itself is a
/// ConcurrentDictionary (thread-safe), which is a common trap: people assume
/// "I used a concurrent collection, so my code is thread-safe." The collection
/// is safe; the read-check-write sequence performed on each Account.Balance is not.
/// </summary>
public class Bank
{
    public ConcurrentDictionary<int, Account> Accounts { get; }

    // Thread-safe log used to record anomalies as they are DETECTED, not prevented.
    public ConcurrentBag<string> RaceLog { get; } = new();

    public Bank(int accountCount, decimal startingBalance)
    {
        Accounts = new ConcurrentDictionary<int, Account>();
        for (int i = 0; i < accountCount; i++)
        {
            Accounts[i] = new Account(i, startingBalance);
        }
    }

    public decimal TotalBalance => Accounts.Values.Sum(a => a.Balance);

    /// <summary>
    /// Classic check-then-act race:
    ///   1. Read from.Balance
    ///   2. Decide if there's enough money
    ///   3. Mutate from.Balance and to.Balance
    /// Steps 1-3 are not atomic. Two threads can both pass step 2 for the same
    /// account before either reaches step 3, and the "-=" / "+=" themselves are
    /// non-atomic read-modify-write operations on a plain decimal field, so even
    /// an update from a single logical transfer can be partially clobbered by
    /// another thread's update to the same account.
    /// </summary>
    public TransferResult Transfer(int fromId, int toId, decimal amount)
    {
        var from = Accounts[fromId];
        var to = Accounts[toId];

        if (from.Balance < amount)
        {
            return new TransferResult(fromId, toId, amount, TransferOutcome.InsufficientFunds);
        }

        // Widen the race window on purpose, the way a real network/DB round trip would.
        // This does not create the bug - it just makes it show up reliably instead of
        // "only sometimes, on a bad day in production."
        Thread.Sleep(0);

        from.Balance -= amount;
        to.Balance += amount;

        if (from.Balance < 0)
        {
            RaceLog.Add(
                $"[RACE DETECTED] Account {from.Id} went negative: {from.Balance:C} " +
                $"after a transfer of {amount:C} to account {to.Id}. " +
                "This is only possible if another thread's debit and this one interleaved.");
        }

        return new TransferResult(fromId, toId, amount, TransferOutcome.Succeeded);
    }
}
