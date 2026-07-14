namespace BankTransfer.Before;

/// <summary>
/// Deliberately unsynchronized account. Balance is a plain mutable field —
/// nothing stops two threads from reading, computing, and writing it at the same time.
/// </summary>
public class Account
{
    public int Id { get; }
    public decimal Balance;

    public Account(int id, decimal balance)
    {
        Id = id;
        Balance = balance;
    }
}
