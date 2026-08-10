using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Billiards.Web.Services;

public sealed class DatabaseBackupStatus
{
    private readonly object _syncRoot = new();

    public DateTimeOffset? LastSuccessfulBackupUtc { get; private set; }
    public string? LastSuccessfulBackupPath { get; private set; }
    public string? LastFailure { get; private set; }

    public void RecordSuccess(DateTimeOffset timestamp, string backupPath)
    {
        lock (_syncRoot)
        {
            LastSuccessfulBackupUtc = timestamp;
            LastSuccessfulBackupPath = backupPath;
            LastFailure = null;
        }
    }

    public void RecordFailure(Exception exception)
    {
        lock (_syncRoot)
        {
            LastFailure = exception.Message;
        }
    }
}

public sealed class DatabaseBackupHealthCheck : IHealthCheck
{
    private readonly DatabaseBackupStatus _status;
    private readonly DatabaseBackupOptions _options;

    public DatabaseBackupHealthCheck(DatabaseBackupStatus status, IOptions<DatabaseBackupOptions> options)
    {
        _status = status;
        _options = options.Value;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (_status.LastFailure is not null)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("The most recent SQLite backup failed.", data: new Dictionary<string, object>
            {
                ["lastFailure"] = _status.LastFailure!
            }));
        }

        if (_status.LastSuccessfulBackupUtc is null)
        {
            return Task.FromResult(HealthCheckResult.Degraded("The first SQLite backup has not completed yet."));
        }

        var maximumAge = TimeSpan.FromHours(_options.IntervalHours * 2);
        if (DateTimeOffset.UtcNow - _status.LastSuccessfulBackupUtc > maximumAge)
        {
            return Task.FromResult(HealthCheckResult.Degraded("The most recent SQLite backup is overdue.", data: new Dictionary<string, object>
            {
                ["lastSuccessfulBackupUtc"] = _status.LastSuccessfulBackupUtc.Value
            }));
        }

        return Task.FromResult(HealthCheckResult.Healthy("SQLite backup is current.", new Dictionary<string, object>
        {
            ["lastSuccessfulBackupUtc"] = _status.LastSuccessfulBackupUtc.Value
        }));
    }
}
