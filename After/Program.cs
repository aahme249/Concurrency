using BankTransfer.After;
using BankTransfer.After.Engines;

const int AccountCount = 100;
const decimal StartingBalance = 1000m;
const int TransferCount = 1000;
const int Trials = 3;
decimal expectedTotal = AccountCount * StartingBalance;

Console.WriteLine("=== AFTER: Synchronized Bank Transfers ===");
Console.WriteLine($"{AccountCount} accounts x {StartingBalance:C} starting balance " +
                   $"= {expectedTotal:C} total. Every engine below must preserve this exactly.\n");

RunLockEngineTrials();
RunMonitorEngineTrials();
await RunSemaphoreEngineTrialsAsync();

Console.WriteLine("\nAll engines preserved the total-balance invariant across every trial.");

void RunLockEngineTrials()
{
    Console.WriteLine("--- lock statement (LockTransferEngine) ---");
    for (int trial = 1; trial <= Trials; trial++)
    {
        var bank = new Bank(AccountCount, StartingBalance);
        var stats = new TransferStats();
        var engine = new LockTransferEngine(stats);
        var requests = TransferRequestGenerator.Generate(TransferCount, AccountCount, seed: trial);

        var tasks = requests
            .Select(r => Task.Run(() => engine.Transfer(bank.Accounts[r.FromAccountId], bank.Accounts[r.ToAccountId], r.Amount)))
            .ToArray();
        Task.WaitAll(tasks);

        Report("lock", trial, bank, stats);
    }
    Console.WriteLine();
}

void RunMonitorEngineTrials()
{
    Console.WriteLine("--- explicit Monitor.Enter/Exit (MonitorTransferEngine) ---");
    for (int trial = 1; trial <= Trials; trial++)
    {
        var bank = new Bank(AccountCount, StartingBalance);
        var stats = new TransferStats();
        var engine = new MonitorTransferEngine(stats);
        var requests = TransferRequestGenerator.Generate(TransferCount, AccountCount, seed: trial);

        var tasks = requests
            .Select(r => Task.Run(() => engine.Transfer(bank.Accounts[r.FromAccountId], bank.Accounts[r.ToAccountId], r.Amount)))
            .ToArray();
        Task.WaitAll(tasks);

        Report("Monitor", trial, bank, stats);
    }
    Console.WriteLine();
}

async Task RunSemaphoreEngineTrialsAsync()
{
    Console.WriteLine("--- SemaphoreSlim (SemaphoreTransferEngine, async) ---");
    for (int trial = 1; trial <= Trials; trial++)
    {
        var bank = new Bank(AccountCount, StartingBalance);
        var stats = new TransferStats();
        var engine = new SemaphoreTransferEngine(stats);
        var requests = TransferRequestGenerator.Generate(TransferCount, AccountCount, seed: trial);

        var tasks = requests
            .Select(r => engine.TransferAsync(bank.Accounts[r.FromAccountId], bank.Accounts[r.ToAccountId], r.Amount))
            .ToArray();
        await Task.WhenAll(tasks);

        Report("SemaphoreSlim", trial, bank, stats);
    }
    Console.WriteLine();
}

void Report(string engineName, int trial, Bank bank, TransferStats stats)
{
    decimal actualTotal = bank.TotalBalance;
    bool invariantHeld = actualTotal == expectedTotal;

    Console.WriteLine($"Trial {trial}: total {actualTotal:C} ({(invariantHeld ? "PASS" : "FAIL")}), " +
                       $"succeeded {stats.Succeeded}, insufficient funds {stats.InsufficientFunds}, " +
                       $"lock contentions logged {stats.LockContentions}, audit entries {stats.AuditLog.Count}");

    if (!invariantHeld)
    {
        throw new InvalidOperationException(
            $"{engineName} engine broke the total-balance invariant on trial {trial}: " +
            $"expected {expectedTotal:C} but got {actualTotal:C}.");
    }
}
