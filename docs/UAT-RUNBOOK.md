# UAT giải đấu hoàn chỉnh

## Phạm vi tự động

Test `FullTournamentUatTests` chạy trên SQLite tạm và xác nhận:

1. Tạo 16 vận động viên/entrant, bốn tier.
2. Chia bốn bảng, mỗi bảng có một người từ mỗi tier.
3. Áp dụng handicap T1–T2 = 1, T1–T3 = 2, T1–T4 = 3.
4. Sinh đủ 24 trận vòng bảng chạm 5.
5. Chạy trận T1–T3 từ 0–2 đến 4–5, nhưng rating chỉ dùng rack thực tế 4–3.
6. Hoàn thành và xác nhận vòng bảng, tính standings.
7. Lấy tám người vào single-elimination, hoàn thành bảy trận bracket.
8. Xác nhận champion, rating transaction và trạng thái giải hoàn tất.

## Nghiệm thu thủ công trên staging

- [ ] Tạo Admin, hai Referee và Viewer; xác nhận đúng RBAC đã chốt.
- [ ] Đăng ký public bằng tên mới và chọn Athlete có sẵn.
- [ ] Kiểm tra màn hình điều khiển trận trên hai trình duyệt và concurrency 409.
- [ ] Kiểm tra live score/public tournament/ranking trên desktop và mobile.
- [ ] In bracket từ trình duyệt nếu quy trình vận hành cần bản giấy.
- [ ] Tạo snapshot và chạy `Test-StagingRestore.ps1`.
- [ ] Restore bundle vào staging thật, recycle app và đăng nhập lại thành công.
- [ ] Ghi người thực hiện, thời gian, artifact version và bundle đã dùng.

UAT staging thật chỉ được đánh dấu hoàn tất sau khi checklist thủ công có người vận hành ký xác nhận; test tự động không thay thế phần này.
