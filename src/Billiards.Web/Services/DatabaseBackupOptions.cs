namespace Billiards.Web.Services;

public sealed class DatabaseBackupOptions
{
    public const string SectionName = "DatabaseBackup";

    public bool Enabled { get; set; }
    public string Directory { get; set; } = string.Empty;
    public int IntervalHours { get; set; } = 24;
    public int RetentionDays { get; set; } = 30;
}
