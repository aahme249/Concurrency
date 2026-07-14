namespace BankTransfer.Before;

public readonly record struct TransferRequest(int FromAccountId, int ToAccountId, decimal Amount);

public static class TransferRequestGenerator
{
    public static List<TransferRequest> Generate(int count, int accountCount, int seed)
    {
        var rng = new Random(seed);
        var requests = new List<TransferRequest>(count);

        for (int i = 0; i < count; i++)
        {
            int from = rng.Next(accountCount);
            int to;
            do
            {
                to = rng.Next(accountCount);
            } while (to == from);

            decimal amount = rng.Next(1, 250);
            requests.Add(new TransferRequest(from, to, amount));
        }

        return requests;
    }
}
