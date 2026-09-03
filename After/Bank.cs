using System.Collections.Concurrent;

namespace BankTransfer.After;

public class Bank
{
    public ConcurrentDictionary<int, Account> Accounts { get; }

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
    /// Deterministic lock ordering: always acquire the lower account Id's lock first.
    /// Two concurrent transfers A->B and B->A can then never each hold one lock while
    /// waiting for the other - the classic circular-wait deadlock precondition is
    /// eliminated, regardless of which locking mechanism the caller uses.
    /// </summary>
    public static (Account First, Account Second) OrderForLocking(Account a, Account b) =>
        a.Id < b.Id ? (a, b) : (b, a);
}
