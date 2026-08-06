# USER-FLOWS

Tài liệu này mô tả chi tiết các luồng người dùng (User Flows) quan trọng nhất trong hệ thống.

---

## Flow 1: Đăng ký tham gia giải đấu (Public Registration)

* **Trigger:** Khách / VĐV click "Đăng ký tham gia ngay" trên trang chi tiết giải đấu.
* **Preconditions:** Giải đấu đang ở trạng thái `RegistrationOpen`.
* **Các bước:**
  1. Người dùng vào trang `/tournaments/{slug}/register`.
  2. Chọn xem bản thân là "Người mới" hay "Đã có tài khoản (VĐV cũ)".
  3. Nhập Tên đăng ký (Bắt buộc).
  4. Nếu chọn VĐV cũ nhưng đổi tên, tick vào ô "Đổi Nickname".
  5. Bấm "Gửi Đăng Ký".
* **Nhánh điều kiện:**
  * **Nhánh 1:** Nếu chọn VĐV cũ -> Gửi kèm `ExistingAthleteId`.
  * **Nhánh 2:** Nếu chọn người mới -> `ExistingAthleteId` = rỗng.
* **Validation:** Tên không được rỗng, độ dài hợp lệ (được kiểm tra qua DataAnnotations trong Model).
* **Error:** 
  * Nếu giải đã đóng đăng ký, ẩn form và hiện thông báo lỗi.
  * Nếu ModelState Invalid, reload form với câu báo lỗi màu đỏ (Validation Summary).
* **Confirmation:** Không có modal xác nhận trước khi gửi.
* **Success result:** 
  * Form biến mất.
  * Hiển thị Alert Success màu xanh "Đăng ký thành công! Đang chờ duyệt".
* **Dữ liệu bị thay đổi:** Tạo ra 1 record `RegistrationRequest` mới trong Database với trạng thái `Pending`.
* **Trang tiếp theo:** Ở lại trang với thông báo thành công, hoặc bấm "Về trang chủ".

---

## Flow 2: Duyệt Đăng ký Giải đấu (Admin Approval)

* **Trigger:** Admin bấm "Duyệt đăng ký" (`/management/tournaments/{id}/registrations`).
* **Preconditions:** Có yêu cầu đang ở trạng thái `Pending`.
* **Các bước:**
  1. Admin xem danh sách Pending.
  2. Tại mỗi yêu cầu, Admin bấm "Duyệt" (Approve) hoặc "Từ chối" (Reject).
* **Nhánh điều kiện:**
  * **Nhánh Approve:** 
    * Kiểm tra `MaxParticipants`. Nếu đã đầy -> Báo lỗi.
    * Nếu yêu cầu là người cũ -> Kiểm tra xem có đổi tên không. Nếu có -> Lưu Log đổi tên, Update `Athlete`.
    * Nếu là người mới -> Tạo bản ghi `Athlete` mới (chuẩn hóa tên).
    * Gán `Status` của yêu cầu là `Approved`.
  * **Nhánh Reject:** Gán `Status` là `Rejected`.
* **Validation:** Check `MaxParticipants` (Giới hạn người tham gia giải).
* **Error:** 
  * Nếu vượt giới hạn: Gán `TempData["ErrorMessage"] = "Không thể duyệt!..."` và chuyển hướng.
* **Confirmation:** Không có confirm dialog (nhưng có nút "Hoàn tác" - Undo).
* **Success result:** Yêu cầu nhảy từ danh sách Pending sang danh sách Processed.
* **Dữ liệu bị thay đổi:** 
  * `RegistrationRequest.Status` cập nhật.
  * Tạo/Sửa `Athlete`.
  * Tạo `AuditLog` (nếu đổi tên).
* **Trang tiếp theo:** Tự động reload lại trang (`RedirectToPage`).

---

## Flow 3: Trọng tài điều khiển tỷ số trận đấu (Match Control)

* **Trigger:** Admin hoặc Trọng tài vào `/management/matches/{id}/control`.
* **Preconditions:** Trận đấu đang ở trạng thái có thể đánh (`Scheduled` hoặc `InProgress`). Không áp dụng cho trận `Walkover` hay đã `Completed`.
* **Các bước:**
  1. Trọng tài bấm "+1" hoặc "-1" cho Player 1 hoặc Player 2.
  2. Bấm "Kết thúc trận đấu" khi xong.
  3. Nếu trạng thái là `AwaitingConfirmation`, bấm "Xác nhận & Tính điểm".
* **Nhánh điều kiện:**
  * **Tăng/Giảm điểm:** Tỷ số không được âm. Gửi `version` (Concurrency) để ngăn xung đột.
  * **Kết thúc:** Nếu chưa đủ điểm chạm (Race) -> Báo lỗi nhẹ nhưng vẫn cho kết thúc sớm (Cảnh báo vàng). Nếu đủ điểm -> Cho kết thúc bình thường.
  * **Tính điểm:** Bấm Xác nhận sẽ kích hoạt tính hệ số ELO và đẩy VĐV thắng vào trận tiếp theo trên Bracket.
* **Validation:** Concurrency Token (`Version` của Match).
* **Error:** 
  * Nếu có admin khác đã cập nhật trước, `TempData["ErrorMessage"]` sẽ hiển thị lỗi xung đột.
* **Confirmation:**
  * Xử thắng (Walkover): Dùng `confirm()`.
  * Kết thúc (Đủ điểm): Dùng `confirm()`.
  * Kết thúc sớm (Chưa đủ điểm): Dùng `confirm('Chưa ai đủ điểm Chạm! Bạn có chắc...')`.
  * Xác nhận & Tính điểm: Dùng `confirm()`.
* **Success result:** Điểm số (UI) được cập nhật (SSR). Socket bắn sự kiện `GlobalUpdateScore` để cập nhật Live màn public.
* **Dữ liệu bị thay đổi:** 
  * Cập nhật `Player1Score`, `Player2Score` vào bảng `Matches`.
  * Cập nhật `Match.Status`.
* **Trang tiếp theo:** Load lại trang hiện tại (trừ khi có điều hướng đặc biệt về Bracket).
