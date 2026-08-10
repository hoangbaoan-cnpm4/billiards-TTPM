using Microsoft.Extensions.Options;

namespace Billiards.Web.Services;

public sealed class DatabaseBackupService : BackgroundService
{
    private readonly DatabaseBackupOptions _options;
    private readonly DatabaseBackupStatus _status;
    private readonly BackupSnapshotService _snapshotService;
    private readonly ILogger<DatabaseBackupService> _logger;

    public DatabaseBackupService(
        IOptions<DatabaseBackupOptions> options,
        DatabaseBackupStatus status,
        BackupSnapshotService snapshotService,
        ILogger<DatabaseBackupService> logger)
    {
        _options = options.Value;
        _status = status;
        _snapshotService = snapshotService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        RunBackup(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(_options.IntervalHours));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            RunBackup(stoppingToken);
        }
    }

    private void RunBackup(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var backupPath = _snapshotService.Create(cancellationToken);
            _status.RecordSuccess(DateTimeOffset.UtcNow, backupPath);
            _logger.LogInformation("Production backup snapshot created at {BackupPath}", backupPath);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _status.RecordFailure(exception);
            _logger.LogError(exception, "Production backup snapshot failed.");
        }
    }
}
