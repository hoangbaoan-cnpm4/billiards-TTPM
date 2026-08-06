# FORMS-AND-VALIDATION

Tài liệu này thống kê các Form giao diện và quy tắc Validation đang được áp dụng.

## 1. Form Đăng ký VĐV (Public Registration)
* **File:** `Pages/Public/Tournaments/Register.cshtml`
* **Loại Form:** Tương tác tạo mới (POST).
* **Các trường dữ liệu (Inputs):**
  * `ExistingAthleteId` (Select): Chọn VĐV cũ. Optional.
  * `ChangeName` (Checkbox): Check để nhập tên mới. Trạng thái ẩn/hiện dựa vào JS.
  * `PlayerName` (Text): Nhập họ và tên.
* **Quy tắc Validation (Phía Client/Server):**
  * `PlayerName`: Bắt buộc nhập (Required). Dùng thuộc tính `[Required]` của ASP.NET.
  * Nếu Validation lỗi, `asp-validation-summary` sẽ hiển thị text màu đỏ (ModelOnly error).
* **UI Behavior:**
  * Ẩn/hiện trường nhập Tên phụ thuộc vào Dropdown "VĐV Cũ" (Dùng Vanilla JS sự kiện `change`).
  * Có text giải thích nhỏ `form-text text-primary`.

## 2. Form Duyệt Đăng ký / Thay đổi trạng thái (Admin Postbacks)
* **File:** `Management/Tournaments/Details.cshtml` & `Registrations.cshtml`
* **Loại Form:** Thao tác POST inline (Ẩn input, chỉ có nút Submit).
* **Các trường dữ liệu:**
  * Thông tin truyền qua route (Ví dụ: `asp-route-status="RegistrationOpen"`, `asp-route-requestId="..."`).
  * Anti-forgery token (Tự động sinh bởi Razor Pages để chống CSRF).
* **Quy tắc Validation:**
  * Kiểm tra Logic Server (Ví dụ: Số người duyệt có vượt quá `MaxParticipants` không).
* **UI Behavior:**
  * Sử dụng thuộc tính HTML `onclick="return confirm('...')"` để ngăn chặn click nhầm.

## 3. Form Cập nhật Tỷ số (Match Control)
* **File:** `Pages/Management/Matches/Control.cshtml`
* **Loại Form:** Multiple Inline Forms. Mỗi nút (+1, -1, Walkover, EndMatch) là một thẻ `<form method="post">` riêng biệt.
* **Các trường dữ liệu:**
  * `id`: ID của trận đấu.
  * `p1`, `p2`: Số điểm tăng/giảm (+1, -1, 0).
  * `version`: Chuỗi UUID (Concurrency Token) ẩn trong Route để chống ghi đè dữ liệu.
* **Quy tắc Validation:**
  * Version mismatch: Nếu phiên bản gửi lên không khớp DB, Server trả về lỗi qua `TempData["ErrorMessage"]`.
  * Ràng buộc Race: Server so sánh điểm hiện tại với cấu hình điểm chạm (Race).
* **UI Behavior:**
  * Nếu điểm chưa tới Race mà bấm "Kết thúc", JS confirm sẽ hiển thị text cảnh báo khắt khe hơn.

## Nhận xét cho Redesign
* Việc Validation phía Client đang dùng script chuẩn của ASP.NET Core (`jquery.validate.unobtrusive`), khá nhẹ nhưng style báo lỗi mặc định (chữ đỏ nhỏ) có thể kém thân thiện. Cần cải thiện thiết kế Error Message input field.
* Các Inline Form POST có thể dẫn đến việc "giật" màn hình mỗi khi nhấn +1 / -1. Nếu redesign, nên cân nhắc dùng AJAX/Fetch API kết hợp Toast Notification để mượt mà hơn cho trải nghiệm Trọng tài.
