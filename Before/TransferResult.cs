namespace BankTransfer.Before;

public enum TransferOutcome
{
    Succeeded,
    InsufficientFunds
}

public readonly record struct TransferResult(
    int FromAccountId,
    int ToAccountId,
    decimal Amount,
    TransferOutcome Outcome);
