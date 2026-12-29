using System.Text;
using Billiards.Web.Data;
using Billiards.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

Console.OutputEncoding = Encoding.UTF8;

var options = ParseArguments(args);
if (options is null)
{
    PrintUsage();
    return 2;
}

var databasePath = Path.GetFullPath(options.DatabasePath);
if (!File.Exists(databasePath))
{
    Console.Error.WriteLine($"Không tìm thấy database: {databasePath}");
    return 2;
}

if (options.Commit && !options.ConfirmApplicationStopped)
{
    Console.Error.WriteLine("Chế độ commit yêu cầu --confirm-application-stopped.");
    return 2;
}

var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = databasePath,
    Mode = SqliteOpenMode.ReadWrite,
    Cache = SqliteCacheMode.Private,
    Pooling = false
}.ToString();

await using var connection = new SqliteConnection(connectionString);
await connection.OpenAsync();

await using (var pragma = connection.CreateCommand())
{
    pragma.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
    await pragma.ExecuteNonQueryAsync();
}

await using (var integrity = connection.CreateCommand())
{
    integrity.CommandText = "PRAGMA integrity_check;";
    var result = (await integrity.ExecuteScalarAsync())?.ToString();
    if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine($"PRAGMA integrity_check thất bại: {result}");
        return 1;
    }
}

var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
    .UseSqlite(connection)
    .Options;

await using var context = new AppDbContext(dbOptions);
var pendingMigrations = await context.Database.GetPendingMigrationsAsync();
if (pendingMigrations.Any())
{
    Console.Error.WriteLine($"Database còn migration chưa áp dụng: {string.Join(", ", pendingMigrations)}");
    return 1;
}

var beforeAthletes = await context.Athletes
    .AsNoTracking()
    .ToDictionaryAsync(athlete => athlete.Id, athlete => new AthleteState(
        athlete.DisplayName,
        athlete.GlobalRating,
        athlete.RatedMatchCount));
var beforeTransactions = await context.RatingTransactions
    .AsNoTracking()
    .ToDictionaryAsync(
        transaction => (transaction.MatchId, transaction.AthleteId),
        transaction => new TransactionState(
            transaction.RatingBefore,
            transaction.Delta,
            transaction.RatingAfter));
var beforeMatchIds = beforeTransactions.Keys.Select(key => key.MatchId).ToHashSet();

await using var transaction = await context.Database.BeginTransactionAsync();

try
{
    var service = new RatingService(context);
    await service.RebuildAllFromHistoryAsync();
    context.ChangeTracker.Clear();

    var afterAthletes = await context.Athletes
        .AsNoTracking()
        .ToDictionaryAsync(athlete => athlete.Id, athlete => new AthleteState(
            athlete.DisplayName,
            athlete.GlobalRating,
            athlete.RatedMatchCount));
    var afterTransactions = await context.RatingTransactions
        .AsNoTracking()
        .OrderBy(item => item.CreatedAtUtc)
        .ThenBy(item => item.Id)
        .ToListAsync();

    ValidateRebuild(beforeTransactions.Count, beforeMatchIds, afterAthletes, afterTransactions);

    Console.WriteLine(options.Commit ? "CHẾ ĐỘ: COMMIT" : "CHẾ ĐỘ: DRY-RUN");
    Console.WriteLine($"Database: {databasePath}");
    Console.WriteLine();
    Console.WriteLine("Thay đổi rating cuối:");

    var athleteChangeCount = 0;
    foreach (var (athleteId, after) in afterAthletes.OrderBy(pair => pair.Value.DisplayName))
    {
        if (!beforeAthletes.TryGetValue(athleteId, out var before) ||
            before.GlobalRating == after.GlobalRating && before.RatedMatchCount == after.RatedMatchCount)
        {
            continue;
        }

        athleteChangeCount++;
        Console.WriteLine(
            $"- {after.DisplayName}: rating {before.GlobalRating} -> {after.GlobalRating}; " +
            $"số trận {before.RatedMatchCount} -> {after.RatedMatchCount}");
    }

    if (athleteChangeCount == 0) Console.WriteLine("- Không có thay đổi.");

    Console.WriteLine();
    Console.WriteLine("Transaction thay đổi:");
    var transactionChangeCount = 0;
    foreach (var after in afterTransactions.OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id))
    {
        var key = (after.MatchId, after.AthleteId);
        if (!beforeTransactions.TryGetValue(key, out var before) ||
            before.RatingBefore == after.RatingBefore &&
            before.Delta == after.Delta &&
            before.RatingAfter == after.RatingAfter)
        {
            continue;
        }

        transactionChangeCount++;
        var athleteName = afterAthletes[after.AthleteId].DisplayName;
        Console.WriteLine(
            $"- Trận #{after.MatchId}, {athleteName}: " +
            $"{before.RatingBefore}/{before.Delta:+#;-#;0}/{before.RatingAfter} -> " +
            $"{after.RatingBefore}/{after.Delta:+#;-#;0}/{after.RatingAfter}");
    }

    if (transactionChangeCount == 0) Console.WriteLine("- Không có thay đổi.");

    Console.WriteLine();
    Console.WriteLine("Kiểm tra toàn vẹn sau rebuild: ĐẠT");

    if (options.Commit)
    {
        await transaction.CommitAsync();
        Console.WriteLine("Đã COMMIT thay đổi.");
    }
    else
    {
        await transaction.RollbackAsync();
        Console.WriteLine("Đã ROLLBACK dry-run; database không thay đổi.");
    }

    return 0;
}
catch (Exception exception)
{
    await transaction.RollbackAsync();
    Console.Error.WriteLine($"Rebuild thất bại; đã rollback. {exception.Message}");
    return 1;
}

static void ValidateRebuild(
    int beforeTransactionCount,
    HashSet<int> beforeMatchIds,
    IReadOnlyDictionary<Guid, AthleteState> athletes,
    IReadOnlyList<Billiards.Web.Domain.Entities.RatingTransaction> transactions)
{
    if (transactions.Count != beforeTransactionCount)
        throw new InvalidOperationException(
            $"Số transaction thay đổi bất thường: {beforeTransactionCount} -> {transactions.Count}.");

    var afterMatchIds = transactions.Select(item => item.MatchId).ToHashSet();
    if (!beforeMatchIds.SetEquals(afterMatchIds))
        throw new InvalidOperationException("Danh sách trận rating thay đổi bất thường.");

    var incompleteMatch = transactions
        .GroupBy(item => item.MatchId)
        .FirstOrDefault(group => group.Count() != 2);
    if (incompleteMatch is not null)
        throw new InvalidOperationException($"Trận #{incompleteMatch.Key} không có đúng hai transaction.");

    foreach (var item in transactions)
    {
        if (item.RatingBefore + item.Delta != item.RatingAfter)
            throw new InvalidOperationException($"Phép tính transaction trận #{item.MatchId} không hợp lệ.");
    }

    foreach (var history in transactions.GroupBy(item => item.AthleteId))
    {
        var ordered = history.OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id).ToList();
        for (var index = 1; index < ordered.Count; index++)
        {
            if (ordered[index - 1].RatingAfter != ordered[index].RatingBefore)
            {
                throw new InvalidOperationException(
                    $"Lịch sử rating không liên tục cho athlete {history.Key} giữa " +
                    $"trận #{ordered[index - 1].MatchId} và #{ordered[index].MatchId}.");
            }
        }

        var athlete = athletes[history.Key];
        if (athlete.GlobalRating != ordered[^1].RatingAfter)
            throw new InvalidOperationException(
                $"Rating hiện tại của {athlete.DisplayName} không khớp transaction cuối.");
        if (athlete.RatedMatchCount != ordered.Count)
            throw new InvalidOperationException(
                $"Số trận rating của {athlete.DisplayName} không khớp lịch sử.");
    }
}

static MaintenanceOptions? ParseArguments(string[] arguments)
{
    string? database = null;
    var dryRun = false;
    var commit = false;
    var confirmStopped = false;

    for (var index = 0; index < arguments.Length; index++)
    {
        switch (arguments[index])
        {
            case "--database" when index + 1 < arguments.Length:
                database = arguments[++index];
                break;
            case "--dry-run":
                dryRun = true;
                break;
            case "--commit":
                commit = true;
                break;
            case "--confirm-application-stopped":
                confirmStopped = true;
                break;
            default:
                return null;
        }
    }

    if (string.IsNullOrWhiteSpace(database) || dryRun == commit) return null;
    return new MaintenanceOptions(database, commit, confirmStopped);
}

static void PrintUsage()
{
    Console.WriteLine("Cách dùng:");
    Console.WriteLine("  Billiards.RatingMaintenance.exe --database <path> --dry-run");
    Console.WriteLine("  Billiards.RatingMaintenance.exe --database <path> --commit --confirm-application-stopped");
}

internal sealed record MaintenanceOptions(
    string DatabasePath,
    bool Commit,
    bool ConfirmApplicationStopped);

internal sealed record AthleteState(
    string DisplayName,
    int GlobalRating,
    int RatedMatchCount);

internal sealed record TransactionState(
    int RatingBefore,
    int Delta,
    int RatingAfter);
