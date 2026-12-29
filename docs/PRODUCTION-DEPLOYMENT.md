# Runbook triển khai production nội bộ

## 1. Cấu hình bắt buộc

Ứng dụng từ chối khởi động ở `Production` nếu thiếu:

- `ConnectionStrings__DefaultConnection`: SQLite nằm ngoài thư mục release.
- `DataProtection__KeysPath`: đường dẫn tuyệt đối, nằm ngoài release.
- `DatabaseBackup__Enabled=true`.
- `DatabaseBackup__Directory`: đường dẫn backup tuyệt đối, khác ổ đĩa dữ liệu nếu có thể.
- `AllowedHosts`: hostname thật, không dùng `*`.
- `BOOTSTRAP_ADMIN_USERNAME` và `BOOTSTRAP_ADMIN_PASSWORD` cho lần khởi động đầu tiên.

Sau khi tạo admin đầu tiên, xóa `BOOTSTRAP_ADMIN_PASSWORD` khỏi cấu hình. Chỉ Application Pool identity và quản trị viên máy chủ được đọc database, keys và backup.

## 2. Quy trình phát hành

1. Chạy `scripts/deploy/Build-Release.ps1 -Version <version>` hoặc tải artifact đã qua CI.
2. Kiểm tra artifact có thư mục `app`, `migration/efbundle.exe` và operations scripts.
3. Dừng IIS Application Pool.
4. Xác nhận snapshot database + key ring mới nhất đã hoàn thành và `manifest.json` hợp lệ.
5. Chạy `Invoke-DatabaseMigration.ps1` với connection string production.
6. Nếu migration thành công, triển khai thư mục `app` vào release mới và chuyển `current`.
7. Khởi động Application Pool.
8. Kiểm tra `/healthz`, đăng nhập, trang ranking public và giải gần nhất.

Không chạy `dotnet ef database update` thủ công từ source trên server. Không bật auto-migration production.

## 3. Backup

Hosted service tạo snapshot ngay khi ứng dụng khởi động và sau mỗi `IntervalHours`. Snapshot chỉ xuất hiện dưới tên chính thức sau khi:

- SQLite Online Backup hoàn tất;
- `PRAGMA integrity_check` trả `ok`;
- Data Protection key ring được sao chép ổn định;
- manifest SHA-256 được ghi hoàn tất.

Health check chuyển unhealthy khi lần backup gần nhất lỗi và degraded khi backup quá hạn. Snapshot cũ hơn `RetentionDays` được xóa.

## 4. Restore

1. Dừng hoàn toàn IIS Application Pool.
2. Chạy verify trước:

```powershell
./scripts/operations/Restore-Backup.ps1 -BackupBundle <bundle> `
  -DatabasePath <database> -DataProtectionKeysPath <keys> -VerifyOnly
```

3. Chạy restore với `-ConfirmApplicationStopped`.
4. Script giữ database và key ring cũ cạnh đường dẫn đích với hậu tố `pre-restore-<timestamp>`.
5. Khởi động lại Application Pool.
6. Kiểm tra `/healthz`, đăng nhập, giải gần nhất, trận lịch sử và ranking.

Diễn tập trên bản sao dùng:

```powershell
./scripts/operations/Test-StagingRestore.ps1 -BackupBundle <bundle>
```

## 5. Rollback release

1. Dừng Application Pool.
2. Khôi phục snapshot tương thích với release cũ.
3. Chuyển `current` về release cũ.
4. Khởi động pool và thực hiện smoke test.
5. Giữ lại database/key ring lỗi và log để điều tra.

Không rollback riêng binary khi migration không backward-compatible; database và binary phải cùng phiên bản tương thích.

## 6. Kiểm tra sau triển khai

- `/healthz` trả HTTP 200.
- Login vẫn hợp lệ sau recycle pool, chứng minh key ring bền vững.
- Snapshot mới có database, keys, manifest và checksum hợp lệ.
- `Viewer` không vào management; `Referee` chỉ vận hành trận; `Admin` có toàn quyền.
- Không có HTTP 5xx, SQLite locked kéo dài hoặc lỗi backup.
