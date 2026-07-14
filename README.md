# Bank Transfer Concurrency Demo

A minimal .NET 9 solution that simulates **1,000 concurrent transfers across 100
accounts**, twice: once with a deliberately broken (unsynchronized) transfer
engine, and once with three different fixed engines. It exists to show, with
runnable code, what a race condition in money-moving code actually looks like
and how `lock`, `Monitor.Enter`/`Monitor.Exit`, and `SemaphoreSlim` each fix it.

```
BankTransferSystem/
├── Before/   unsynchronized engine - the bug
└── After/    three synchronized engines - the fixes
```

## Running it

```bash
# The bug - total balance will drift on essentially every run
dotnet run --project Before

# The fixes - total balance is exactly preserved on every run, every engine
dotnet run --project After
```

## The race condition (Before/)

`Before/Bank.cs` implements a transfer as the textbook three steps:

```csharp
if (from.Balance < amount)
    return Fail();

from.Balance -= amount;
to.Balance += amount;
```

This looks fine reading top to bottom on one thread. Run it from 1,000
concurrent tasks and it breaks in two independent ways:

1. **Check-then-act race.** Two threads can both read `from.Balance` and both
   pass the `< amount` check before either one writes back, over-drawing an
   account past what its own logic should ever allow.
2. **Non-atomic read-modify-write.** `from.Balance -= amount` is not one
   operation - it's read, subtract, write. If two threads do this to the
   *same* account concurrently, one thread's write can be silently
   overwritten by the other's, a classic **lost update**. Because a transfer
   touches two accounts independently (a lost update on the debit side and a
   lost update on the credit side are two separate coin flips), money isn't
   just misallocated - it can be created or destroyed outright.

The account store itself (`ConcurrentDictionary<int, Account>`) *is*
thread-safe - that's a deliberate trap. It's a common misconception that
using a concurrent collection makes the code inside it thread-safe. The
collection protects its own internal structure; it says nothing about the
composite read-check-write sequence performed on the `Account` objects it
hands out.

`Bank.RaceLog` (a `ConcurrentBag<string>`) records anomalies as they're
**detected**, not prevented - e.g. an account balance going negative, which
can only happen if two debits interleaved past the balance check. `Program.cs`
additionally re-derives the sum of every account balance before and after each
trial and flags any drift from the known starting total.

Sample output (5 trials, 100 accounts × $1,000 = $100,000 total):

```
Trial 1: expected $100,000.00, actual $100,153.00, drift $153.00, negative-balance accounts: 0, anomalies logged: 1
[RACE DETECTED] Trial 1: total balance drifted by $153.00 even though no money was created or destroyed by the business logic.
Trial 2: expected $100,000.00, actual $100,297.00, drift $297.00, ...
Trial 3: expected $100,000.00, actual $100,265.00, drift $265.00, ...
Trial 4: expected $100,000.00, actual $99,870.00,  drift -$130.00, ...
Trial 5: expected $100,000.00, actual $100,117.00, drift $117.00, ...

5/5 trials showed the total-balance invariant break.
```

Five out of five trials broke the one invariant that must never break: the
total amount of money in the bank. Anomalies are also written to
`race-conditions.log`.

## The fixes (After/)

`After/Account.cs` adds the synchronization primitives each engine needs
(`SyncRoot` for `lock`/`Monitor`, a `SemaphoreSlim` for the async engine).
Three engines in `After/Engines/` implement the same transfer logic, each
protected a different way:

| Engine | Primitive | Notes |
|---|---|---|
| `LockTransferEngine` | `lock` statement | The idiomatic choice for synchronous code. |
| `MonitorTransferEngine` | `Monitor.Enter` / `Monitor.Exit` | What `lock` desugars to, written out explicitly with `try`/`finally`, plus `Monitor.TryEnter` with a timeout to detect and log lock contention rather than blocking forever. |
| `SemaphoreTransferEngine` | `SemaphoreSlim` (1,1) | `WaitAsync`/`Release` - the only one of the three that doesn't block a thread, so it's the right tool once a transfer needs to `await` something (a real DB/network call, for example). |

All three take out **two locks** - one per account involved in the transfer -
before touching any balance, so the check and the debit/credit happen as one
atomic unit.

### Avoiding deadlock: consistent lock ordering

Locking two accounts at once is exactly how you get a deadlock: thread A
transfers `1 -> 2` and locks account 1 first, while thread B transfers
`2 -> 1` and locks account 2 first; each then blocks forever waiting for the
other's lock. `Bank.OrderForLocking` fixes this by always acquiring the
**lower account Id's lock first**, regardless of transfer direction:

```csharp
public static (Account First, Account Second) OrderForLocking(Account a, Account b) =>
    a.Id < b.Id ? (a, b) : (b, a);
```

With a total order on lock acquisition, circular waits are structurally
impossible - every engine uses this same helper.

### Why `Interlocked` isn't used on the balance

`Interlocked` only has atomic operations for `int`, `long`, `IntPtr`/`UIntPtr`,
object references, and `Exchange`/`CompareExchange` overloads for `float`/
`double` - there's no atomic op for `decimal`, so it can't protect
`Account.Balance` directly. Instead, `TransferStats` uses
`Interlocked.Increment` for the counters that *can* be plain integers
(successful transfers, insufficient-funds count, lock-contention count) so
those stay lock-free and cheap even under heavy concurrency. `TransferStats`
also uses a `ConcurrentQueue<TransferResult>` as an append-only audit log that
every thread can write to without any manual locking - the concurrent
collection is genuinely doing the thread-safety work here, unlike in the
`Before` version where it was covering for unsafe code sitting right next to it.

### Verification

`Program.cs` recomputes the bank's total balance after every trial of every
engine and throws if it doesn't exactly equal the starting total - the demo
fails loudly if the invariant is ever violated, rather than just printing a
warning. Sample output (3 trials per engine, 1,000 transfers each):

```
--- lock statement (LockTransferEngine) ---
Trial 1: total $100,000.00 (PASS), succeeded 973, insufficient funds 27, lock contentions logged 0, audit entries 1000
Trial 2: total $100,000.00 (PASS), succeeded 972, insufficient funds 28, lock contentions logged 0, audit entries 1000
Trial 3: total $100,000.00 (PASS), succeeded 967, insufficient funds 33, lock contentions logged 0, audit entries 1000

--- explicit Monitor.Enter/Exit (MonitorTransferEngine) ---
Trial 1: total $100,000.00 (PASS), ...
--- SemaphoreSlim (SemaphoreTransferEngine, async) ---
Trial 1: total $100,000.00 (PASS), ...

All engines preserved the total-balance invariant across every trial.
```

Every trial, every engine: exactly $100,000.00. "Insufficient funds" results
are expected and correct - they're the engine legitimately rejecting a
transfer, not a bug.

## Requirements coverage

- **1,000 concurrent transfers / 100 accounts**: both `Program.cs` files fire
  1,000 `Task`s at once across the thread pool against a 100-account bank.
- **Detect and log race conditions**: `Before/Bank.RaceLog`
  (`ConcurrentBag<string>`) plus the total-balance drift check in
  `Before/Program.cs`, written to `race-conditions.log`.
- **Fix using `Monitor.Enter`/`Exit`, `lock`, and `SemaphoreSlim`**: one engine
  per primitive in `After/Engines/`.
- **Verify total balance remains constant**: `After/Program.cs` asserts the
  invariant after every trial for every engine and throws on violation.
