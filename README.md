# Billiards TTPM

Ứng dụng quản lý giải billiards nội bộ, xây dựng bằng ASP.NET Core Razor Pages, EF Core và SQLite. Production V1 hỗ trợ Singles có rating và Doubles không tính rating, với RBAC `Admin`/`Referee`/`Viewer`.

## Yêu cầu phát triển

- .NET SDK theo [`global.json`](global.json).
- Node.js `22.12.0` hoặc bản vá tương thích.
- PowerShell 5.1 trên Windows hoặc PowerShell 7 cho các script build/deploy/restore.

## Khởi tạo và kiểm tra

```powershell
dotnet tool restore
dotnet restore Billiards.slnx
npm ci --prefix src/Billiards.Web
npm run build --prefix src/Billiards.Web
dotnet test Billiards.slnx -c Release
```

Chạy local lần đầu cần cấu hình tài khoản bootstrap bằng biến môi trường:

```powershell
$env:BOOTSTRAP_ADMIN_USERNAME = 'admin'
$env:BOOTSTRAP_ADMIN_PASSWORD = 'replace-with-a-strong-unique-password'
dotnet run --project src/Billiards.Web/Billiards.Web.csproj
```

Không commit mật khẩu, database, Data Protection keys hay `appsettings.Production.json`.

## Build artifact production

```powershell
./scripts/deploy/Build-Release.ps1 -Version 1.0.0
```

Artifact bao gồm ứng dụng IIS và `efbundle.exe`. Database production không tự migrate khi ứng dụng khởi động. Sau khi dừng IIS Application Pool và tạo backup, chạy migration riêng:

```powershell
./scripts/deploy/Invoke-DatabaseMigration.ps1 `
  -MigrationBundle ./artifacts/release-1.0.0/migration/efbundle.exe `
  -ConnectionString 'Data Source=D:\Apps\Billiards\data\billiards.db'
```

## Backup và restore

Mỗi snapshot là một thư mục `billiards-<UTC timestamp>` chứa:

- `database.db` được tạo bằng SQLite Online Backup API và kiểm tra integrity;
- `data-protection-keys/` cùng thời điểm;
- `manifest.json` chứa kích thước và SHA-256.

Restore luôn phải dừng ứng dụng trước:

```powershell
./scripts/operations/Restore-Backup.ps1 `
  -BackupBundle 'E:\BilliardsBackups\billiards-20260810-010000-000' `
  -DatabasePath 'D:\Apps\Billiards\data\billiards.db' `
  -DataProtectionKeysPath 'D:\Apps\Billiards\keys' `
  -ConfirmApplicationStopped
```

Xem runbook đầy đủ tại [docs/PRODUCTION-DEPLOYMENT.md](docs/PRODUCTION-DEPLOYMENT.md) và checklist nghiệm thu tại [docs/UAT-RUNBOOK.md](docs/UAT-RUNBOOK.md).
