using System.Security.Cryptography;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Billiards.Web.Services;

public sealed record BackupFileManifest(string RelativePath, long Length, string Sha256);

public sealed record BackupManifest(
    int FormatVersion,
    DateTimeOffset CreatedAtUtc,
    string ApplicationName,
    string ApplicationVersion,
    BackupFileManifest Database,
    IReadOnlyList<BackupFileManifest> DataProtectionKeys);

public sealed class BackupSnapshotService
{
    public const string BundlePrefix = "billiards-";
    public const string DatabaseFileName = "database.db";
    public const string KeysDirectoryName = "data-protection-keys";
    public const string ManifestFileName = "manifest.json";

    private readonly string _connectionString;
    private readonly string _keysDirectory;
    private readonly string _applicationName;
    private readonly DatabaseBackupOptions _options;
    private readonly ILogger<BackupSnapshotService> _logger;

    public BackupSnapshotService(
        IConfiguration configuration,
        IOptions<DatabaseBackupOptions> options,
        ILogger<BackupSnapshotService> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        _keysDirectory = configuration["DataProtection:KeysPath"]
            ?? throw new InvalidOperationException("DataProtection:KeysPath is required when database backup is enabled.");
        _applicationName = configuration["DataProtection:ApplicationName"] ?? "Billiards.TTPM";
        _options = options.Value;
        _logger = logger;
    }

    public string Create(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var backupRoot = Path.GetFullPath(_options.Directory);
        var keysRoot = Path.GetFullPath(_keysDirectory);
        if (!Directory.Exists(keysRoot))
            throw new DirectoryNotFoundException($"Data Protection keys directory does not exist: {keysRoot}");

        Directory.CreateDirectory(backupRoot);
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
        var bundleName = $"{BundlePrefix}{timestamp}";
        var bundlePath = Path.Combine(backupRoot, bundleName);
        var temporaryPath = Path.Combine(backupRoot, $".{bundleName}.tmp-{Guid.NewGuid():N}");

        Directory.CreateDirectory(temporaryPath);
        try
        {
            var databasePath = Path.Combine(temporaryPath, DatabaseFileName);
            CreateConsistentDatabaseBackup(databasePath);
            ValidateDatabase(databasePath);

            var targetKeysDirectory = Path.Combine(temporaryPath, KeysDirectoryName);
            var keyFiles = CopyStableKeyRing(keysRoot, targetKeysDirectory, cancellationToken);
            var manifest = new BackupManifest(
                FormatVersion: 1,
                CreatedAtUtc: DateTimeOffset.UtcNow,
                ApplicationName: _applicationName,
                ApplicationVersion: typeof(BackupSnapshotService).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? typeof(BackupSnapshotService).Assembly.GetName().Version?.ToString()
                    ?? "unknown",
                Database: BuildFileManifest(temporaryPath, databasePath),
                DataProtectionKeys: keyFiles
                    .Select(path => BuildFileManifest(temporaryPath, path))
                    .OrderBy(file => file.RelativePath, StringComparer.Ordinal)
                    .ToArray());

            var manifestJson = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(temporaryPath, ManifestFileName), manifestJson);
            Directory.Move(temporaryPath, bundlePath);

            DeleteExpiredBackups(backupRoot);
            _logger.LogInformation("Production backup snapshot created at {BackupPath}", bundlePath);
            return bundlePath;
        }
        catch
        {
            if (Directory.Exists(temporaryPath)) Directory.Delete(temporaryPath, recursive: true);
            throw;
        }
    }

    private void CreateConsistentDatabaseBackup(string destinationPath)
    {
        var sourceConnection = new SqliteConnectionStringBuilder(_connectionString) { Pooling = false };
        var destinationConnection = new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Pooling = false
        };
        using var source = new SqliteConnection(sourceConnection.ConnectionString);
        using var destination = new SqliteConnection(destinationConnection.ConnectionString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static void ValidateDatabase(string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        using var connection = new SqliteConnection(connectionString.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        var result = command.ExecuteScalar()?.ToString();
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SQLite backup integrity check failed: {result ?? "no result"}");
    }

    private static IReadOnlyList<string> CopyStableKeyRing(
        string sourceDirectory,
        string targetDirectory,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var before = ReadKeyRingState(sourceDirectory);
            if (before.Count == 0)
                throw new InvalidDataException("Data Protection key ring is empty; refusing to create an incomplete backup.");

            if (Directory.Exists(targetDirectory)) Directory.Delete(targetDirectory, recursive: true);
            Directory.CreateDirectory(targetDirectory);
            foreach (var key in before)
            {
                File.Copy(key.FullPath, Path.Combine(targetDirectory, key.Name), overwrite: false);
            }

            var after = ReadKeyRingState(sourceDirectory);
            if (before.SequenceEqual(after))
            {
                return before.Select(key => Path.Combine(targetDirectory, key.Name)).ToArray();
            }
        }

        throw new IOException("Data Protection key ring changed repeatedly while the backup snapshot was being created.");
    }

    private static IReadOnlyList<KeyFileState> ReadKeyRingState(string directory) =>
        Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderBy(file => file.Name, StringComparer.Ordinal)
            .Select(file => new KeyFileState(file.Name, file.FullName, file.Length, file.LastWriteTimeUtc.Ticks))
            .ToArray();

    private static BackupFileManifest BuildFileManifest(string root, string path)
    {
        using var stream = File.OpenRead(path);
        var hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        return new BackupFileManifest(
            Path.GetRelativePath(root, path).Replace('\\', '/'),
            stream.Length,
            hash);
    }

    private void DeleteExpiredBackups(string backupRoot)
    {
        var expiry = DateTime.UtcNow.AddDays(-_options.RetentionDays);
        foreach (var directory in Directory.EnumerateDirectories(backupRoot, $"{BundlePrefix}*"))
        {
            if (Directory.GetLastWriteTimeUtc(directory) >= expiry) continue;

            try
            {
                Directory.Delete(directory, recursive: true);
                _logger.LogInformation("Expired production backup deleted at {BackupPath}", directory);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "Could not delete expired backup at {BackupPath}", directory);
            }
        }
    }

    private sealed record KeyFileState(string Name, string FullPath, long Length, long LastWriteTicks);
}
