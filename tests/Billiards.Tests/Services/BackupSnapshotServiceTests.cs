using System.Text.Json;
using System.Diagnostics;
using Billiards.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Billiards.Tests.Services;

public sealed class BackupSnapshotServiceTests
{
    [Fact]
    public void StagingRestoreRehearsal_RestoresSnapshotIntoDisposableTargets()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), $"billiards-restore-test-{Guid.NewGuid():N}");
        var sourceDatabase = Path.Combine(testRoot, "source", "billiards.db");
        var keysDirectory = Path.Combine(testRoot, "keys");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceDatabase)!);
        Directory.CreateDirectory(keysDirectory);

        try
        {
            using (var connection = new SqliteConnection($"Data Source={sourceDatabase};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE RestoreProbe(Value TEXT NOT NULL); INSERT INTO RestoreProbe VALUES ('ok');";
                command.ExecuteNonQuery();
            }
            File.WriteAllText(Path.Combine(keysDirectory, "key-rehearsal.xml"), "<key id=\"rehearsal\" />");
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={sourceDatabase};Pooling=False",
                ["DataProtection:KeysPath"] = keysDirectory
            }).Build();
            var backup = new BackupSnapshotService(
                configuration,
                Options.Create(new DatabaseBackupOptions { Directory = Path.Combine(testRoot, "backups"), RetentionDays = 30 }),
                NullLogger<BackupSnapshotService>.Instance);
            var bundle = backup.Create();
            var repositoryRoot = FindRepositoryRoot();
            var script = Path.Combine(repositoryRoot, "scripts", "operations", "Test-StagingRestore.ps1");
            var shell = OperatingSystem.IsWindows() ? "powershell.exe" : "pwsh";
            var arguments = OperatingSystem.IsWindows()
                ? $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -BackupBundle \"{bundle}\""
                : $"-NoProfile -File \"{script}\" -BackupBundle \"{bundle}\"";
            using var process = Process.Start(new ProcessStartInfo(shell, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            })!;
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit(30_000);

            Assert.True(process.HasExited, "Restore rehearsal did not finish in 30 seconds.");
            Assert.True(process.ExitCode == 0, $"Restore rehearsal failed. Output: {output} Error: {error}");
            Assert.Contains("Staging restore rehearsal passed", output);
        }
        finally
        {
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, recursive: true);
        }
    }

    [Fact]
    public void Create_BundlesConsistentDatabaseKeysAndChecksums()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), $"billiards-backup-test-{Guid.NewGuid():N}");
        var sourceDatabase = Path.Combine(testRoot, "source", "billiards.db");
        var keysDirectory = Path.Combine(testRoot, "keys");
        var backupDirectory = Path.Combine(testRoot, "backups");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceDatabase)!);
        Directory.CreateDirectory(keysDirectory);

        try
        {
            using (var connection = new SqliteConnection($"Data Source={sourceDatabase};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE UatData(Id INTEGER PRIMARY KEY, Value TEXT NOT NULL); INSERT INTO UatData(Value) VALUES ('snapshot-value');";
                command.ExecuteNonQuery();
            }
            File.WriteAllText(Path.Combine(keysDirectory, "key-test.xml"), "<key id=\"uat\" />");

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={sourceDatabase};Pooling=False",
                    ["DataProtection:KeysPath"] = keysDirectory,
                    ["DataProtection:ApplicationName"] = "Billiards.Tests"
                })
                .Build();
            var options = Options.Create(new DatabaseBackupOptions
            {
                Enabled = true,
                Directory = backupDirectory,
                RetentionDays = 30
            });
            var service = new BackupSnapshotService(configuration, options, NullLogger<BackupSnapshotService>.Instance);

            var bundle = service.Create();

            var manifest = JsonSerializer.Deserialize<BackupManifest>(
                File.ReadAllText(Path.Combine(bundle, BackupSnapshotService.ManifestFileName)));
            Assert.NotNull(manifest);
            Assert.Equal(1, manifest.FormatVersion);
            Assert.Equal("Billiards.Tests", manifest.ApplicationName);
            Assert.False(string.IsNullOrWhiteSpace(manifest.ApplicationVersion));
            Assert.Single(manifest.DataProtectionKeys);
            Assert.All([manifest.Database, .. manifest.DataProtectionKeys], file =>
            {
                var fullPath = Path.Combine(bundle, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(fullPath));
                Assert.Equal(file.Length, new FileInfo(fullPath).Length);
                Assert.Equal(64, file.Sha256.Length);
            });

            using (var restored = new SqliteConnection($"Data Source={Path.Combine(bundle, BackupSnapshotService.DatabaseFileName)};Mode=ReadOnly;Pooling=False"))
            {
                restored.Open();
                using var verify = restored.CreateCommand();
                verify.CommandText = "SELECT Value FROM UatData;";
                Assert.Equal("snapshot-value", verify.ExecuteScalar());
            }
        }
        finally
        {
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, recursive: true);
        }
    }

    [Fact]
    public void Create_RejectsEmptyDataProtectionKeyRing()
    {
        var testRoot = Path.Combine(Path.GetTempPath(), $"billiards-backup-test-{Guid.NewGuid():N}");
        var sourceDatabase = Path.Combine(testRoot, "billiards.db");
        var keysDirectory = Path.Combine(testRoot, "keys");
        Directory.CreateDirectory(keysDirectory);

        try
        {
            using (var connection = new SqliteConnection($"Data Source={sourceDatabase};Pooling=False"))
            {
                connection.Open();
            }
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={sourceDatabase};Pooling=False",
                    ["DataProtection:KeysPath"] = keysDirectory
                })
                .Build();
            var service = new BackupSnapshotService(
                configuration,
                Options.Create(new DatabaseBackupOptions { Directory = Path.Combine(testRoot, "backups") }),
                NullLogger<BackupSnapshotService>.Instance);

            var exception = Assert.Throws<InvalidDataException>(() => service.Create());

            Assert.Contains("key ring is empty", exception.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, recursive: true);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Billiards.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
