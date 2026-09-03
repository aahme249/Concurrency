using BankTransfer.Before;

const int AccountCount = 100;
const decimal StartingBalance = 1000m;
const int TransferCount = 1000;
const int Trials = 5;

Console.WriteLine("=== BEFORE: Unsynchronized Bank Transfers ===");
Console.WriteLine($"{AccountCount} accounts x {StartingBalance:C} starting balance " +
                   $"= {AccountCount * StartingBalance:C} total, which must never change.\n");

var allAnomalies = new List<string>();
int trialsWithDrift = 0;

for (int trial = 1; trial <= Trials; trial++)
{
    var bank = new Bank(AccountCount, StartingBalance);
    var requests = TransferRequestGenerator.Generate(TransferCount, AccountCount, seed: trial);
    decimal expectedTotal = bank.TotalBalance;

    // Fire all 1000 transfers at once across the thread pool - genuine concurrency,
    // not just interleaved single-threaded execution.
    var tasks = new Task[requests.Count];
    for (int i = 0; i < requests.Count; i++)
    {
        var r = requests[i];
        tasks[i] = Task.Run(() => bank.Transfer(r.FromAccountId, r.ToAccountId, r.Amount));
    }
    Task.WaitAll(tasks);

    decimal actualTotal = bank.TotalBalance;
    decimal drift = actualTotal - expectedTotal;
    int negativeAccounts = bank.Accounts.Values.Count(a => a.Balance < 0);

    Console.WriteLine($"Trial {trial}: expected {expectedTotal:C}, actual {actualTotal:C}, " +
                       $"drift {drift:C}, negative-balance accounts: {negativeAccounts}, " +
                       $"anomalies logged: {bank.RaceLog.Count}");

    if (drift != 0m)
    {
        trialsWithDrift++;
        var msg = $"[RACE DETECTED] Trial {trial}: total balance drifted by {drift:C} " +
                   "even though no money was created or destroyed by the business logic.";
        Console.WriteLine(msg);
        allAnomalies.Add(msg);
    }

    allAnomalies.AddRange(bank.RaceLog);
}

Console.WriteLine();
Console.WriteLine($"{trialsWithDrift}/{Trials} trials showed the total-balance invariant break.");
Console.WriteLine($"{allAnomalies.Count} total anomalies logged to race-conditions.log");

File.WriteAllLines("race-conditions.log", allAnomalies);
