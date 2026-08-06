# UI-STATES

Tài liệu này tổng hợp các trạng thái giao diện (UI States) hiển thị tới người dùng tại các Component và Screen.

## 1. Trạng thái Empty (Dữ liệu rỗng)
Do không dùng Javascript Framework, các Empty State được xử lý bằng thẻ tĩnh phía Server (Razor `if/else`).
* **Bảng xếp hạng (Leaderboard):** Nếu danh sách rỗng, hiển thị `<div class="text-center p-5 text-muted">Chưa có dữ liệu bảng xếp hạng.</div>`.
* **Sơ đồ giải đấu (Bracket):** 
  * Nếu chưa cấu hình vòng đấu: `<div class="alert alert-light text-center border p-4 text-muted">Giải đấu chưa được cấu hình vòng thi đấu.</div>`.
  * Nếu vòng đấu chưa có trận: `<p class="text-muted fst-italic ms-3">Chưa có lịch thi đấu cho vòng này.</p>`.
* **Danh sách VĐV trong Vòng bảng (Group):** `<td colspan="3" class="text-muted">Chưa có người chơi</td>`.

## 2. Trạng thái Loading / Processing
* **Trạng thái mặc định:** Hệ thống dùng cơ chế Server-Side Rendering (SSR). Khi bấm Link hoặc Submit Form, trình duyệt sẽ xoay trạng thái loading mặc định của Tab (Spinner trình duyệt). Không có Skeleton Loading hoặc Spinners (Bootstrap Spinner) trong mã nguồn HTML.
* **Redesign Opportunity:** Thêm Loading overlay hoặc Nút Submit vô hiệu hóa (disabled + spinner) khi Admin thực hiện các tác vụ nặng (như Chốt danh sách, Sinh Bracket, Sinh Random Draw).

## 3. Trạng thái Error (Lỗi) & Success (Thành công)
Hệ thống sử dụng TempData để pass message giữa các lần Redirect.
* **Success State:**
  * Component: `alert alert-success alert-dismissible fade show`.
  * Có biểu tượng `bi-check-circle-fill`.
  * Vị trí: Dưới thanh Header, trên cùng màn hình nội dung.
* **Error State:**
  * Component: `alert alert-danger`.
  * Dùng khi có lỗi xảy ra (ví dụ: Match Version mismatch khi cập nhật tỷ số).
* **Warning State:**
  * Dùng `alert alert-warning` cho các tính năng chưa khả dụng (Ví dụ: "Giải đấu đã đóng đăng ký").
  * Cảnh báo Vàng trên Match Control: "Cảnh báo: Chưa có VĐV nào đạt đủ điểm Chạm".

## 4. Trạng thái nghiệp vụ trận đấu (Match Status)
Trạng thái này quyết định Badge UI và khả năng thao tác.
* `Scheduled`: Mặc định. Chờ thi đấu.
* `InProgress`: Có thay đổi điểm số đầu tiên.
* `AwaitingConfirmation`: Ai đó bấm kết thúc, nhưng chờ Xác nhận. 
  * *UI State:* Form control điểm bị ẩn, hiện Alert Vàng lớn yêu cầu Admin bấm xác nhận.
* `Confirmed`: Hoàn thành bình thường.
* `Walkover / NoShow`: Hủy do bỏ cuộc.

## 5. Trạng thái Bracket Node Tương lai (Future State)
* Khi Bracket chưa xác định đối thủ (Vì vòng trước chưa xong):
  * Tên người chơi hiện thị: `(Trống / Bye)`.
  * Sơ đồ Bracket có thể bị khóa với cảnh báo: `Sơ đồ nhánh đấu sẽ được công bố chính thức sau khi vòng đấu trước kết thúc.` (Sử dụng `alert alert-info`).
