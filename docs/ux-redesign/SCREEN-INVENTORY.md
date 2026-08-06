# SCREEN-INVENTORY

Tài liệu này thống kê chi tiết các màn hình (Screen) quan trọng nhất trong hệ thống, bao gồm cấu trúc, luồng dữ liệu và trạng thái UI hiện tại để phục vụ việc thiết kế lại (Redesign).

---

## 1. Màn hình: Quản lý chi tiết giải đấu (Management Dashboard)

* **Screen ID:** `MGT-TOUR-DETAILS`
* **Tên:** Tournament Details (Management)
* **Route:** `/management/tournaments/{id:int}`
* **File nguồn:** `Pages/Management/Tournaments/Details.cshtml`
* **Layout được sử dụng:** `_Layout.cshtml` (Mặc định)
* **Người dùng:** Tài khoản vận hành (Admin)
* **Mục tiêu:** Cung cấp cái nhìn tổng quan về một giải đấu và cho phép chuyển đổi trạng thái nghiệp vụ (Workflow) của giải.
* **Dữ liệu hiển thị:**
  * Thống kê (Số yêu cầu chờ duyệt, Số người đã duyệt, Số Tier, Số Vòng đấu).
  * Thông tin chi tiết: Trạng thái, Thời gian đăng ký, Thể thức, Thời gian dự kiến, Giới hạn tham gia, Có tính Ranking không, Mô tả.
* **Form input:** Không có input text (chủ yếu là Form POST qua button).
* **Hành động chính:**
  * Cập nhật trạng thái giải (Mở đăng ký, Đóng đăng ký, Khởi tranh, Bế mạc) thông qua Handler `UpdateStatus`.
* **Hành động phụ:**
  * Seed Data (Sinh dữ liệu giả) - Handler `SeedDummyData`.
  * Chuyển hướng sang các màn hình con (Duyệt đăng ký, Chia Tier, Ma trận chấp, Vòng đấu).
  * Chỉnh sửa giải đấu.
* **Trạng thái nghiệp vụ (Business State):** Nút điều khiển thay đổi linh hoạt tùy thuộc `Model.Tournament.Status` (Draft, RegistrationOpen, SetupLocked, InProgress).
* **Empty state:** Không áp dụng trực tiếp (Giải đấu luôn có thông tin cơ bản).
* **Loading state:** Mặc định của trình duyệt (SSR), không có Loading Skeleton.
* **Error state:** Có sử dụng Alert nếu Action thất bại hoặc qua TempData `SuccessMessage` / `ErrorMessage`.
* **Modal:** Không có Modal. Dùng JS mặc định `confirm('...')`.
* **API/service được gọi:** Gọi trực tiếp `AppDbContext` qua Code-behind (PageModel).
* **Component tái sử dụng:** `Card` (Thống kê), `Alert` (TempData), `Badge` (Trạng thái).
* **Responsive behavior:** Dùng class lưới của Bootstrap (`row-cols-1`, `row-cols-md-2`, `row-cols-lg-4`). Nút Workflow xếp dọc trên Mobile (`flex-column`).
* **Ảnh chụp cần tạo:** Màn hình quản lý tổng quan của giải đấu (Desktop & Mobile).

---

## 2. Màn hình: Bảng điều khiển Trận đấu (Match Control)

* **Screen ID:** `MGT-MATCH-CONTROL`
* **Tên:** Match Control (Referee Dashboard)
* **Route:** `/management/matches/{id:int}/control`
* **File nguồn:** `Pages/Management/Matches/Control.cshtml`
* **Layout được sử dụng:** `_Layout.cshtml`
* **Người dùng:** Trọng tài (hoặc VĐV tự xử) - *Route này được cho phép AllowAnonymous*.
* **Mục tiêu:** Cập nhật tỷ số từng rack cho trận đấu đang diễn ra và xác nhận kết quả.
* **Dữ liệu hiển thị:**
  * Tên 2 VĐV, Hạng (Tier).
  * Tỷ số hiện tại (`Player1Score`, `Player2Score`).
  * Trạng thái trận đấu (`MatchStatus`), Số điểm chạm (`Race`).
* **Form input:** Nút tăng giảm điểm, nút Walkover. Các request đều chứa `version` để chống ghi đè (Optimistic Concurrency).
* **Hành động chính:**
  * Tăng (+1) / Giảm (-1) điểm cho VĐV.
  * Kết thúc trận đấu (EndMatch).
  * Xác nhận kết quả & Tính điểm (ConfirmMatch).
* **Hành động phụ:** Xử thắng (Walkover).
* **Trạng thái nghiệp vụ:**
  * Nếu điểm `< Race`: Hiện nút "Kết thúc sớm" (Cảnh báo màu Vàng).
  * Nếu điểm `>= Race`: Hiện nút "Kết thúc trận đấu".
  * Khi Status là `AwaitingConfirmation`: Hiện khối yêu cầu Xác nhận kết quả.
* **Empty state:** Không xác định từ mã nguồn (Trận đấu luôn phải có ít nhất 1 Player để tồn tại, nếu vắng mặt dùng Walkover).
* **Loading state:** Không có (SSR Postback).
* **Error state:** `TempData["ErrorMessage"]` hiển thị bằng Alert đỏ (Ví dụ: khi mismatch version).
* **Modal:** Không sử dụng (dùng `confirm()`).
* **API/service được gọi:** Handlers `UpdateScore`, `Walkover`, `EndMatch`, `ConfirmMatch`.
* **Component tái sử dụng:** Button (Size lớn cho Mobile chạm dễ), Alert.
* **Responsive behavior:** Bố cục 3 cột (`col-5`, `col-2`, `col-5`), chữ to (Display-1) rất phù hợp cho điện thoại dọc.
* **Ảnh chụp cần tạo:** Giao diện điều khiển trên Mobile (Cần thiết kế Dark mode tối giản để tiết kiệm pin).

---

## 3. Màn hình: Chi tiết Giải đấu Public

* **Screen ID:** `PUB-TOUR-DETAILS`
* **Tên:** Public Tournament Hub
* **Route:** `/tournaments/{slug}`
* **File nguồn:** `Pages/Public/Tournaments/Details.cshtml`
* **Layout được sử dụng:** `_Layout.cshtml`
* **Người dùng:** Khán giả, VĐV.
* **Mục tiêu:** Trung tâm thông tin công khai về một giải đấu.
* **Dữ liệu hiển thị:**
  * Tab Tổng quan: Mô tả, Điều lệ (hiển thị bằng Markdown parsing), Lịch trình, Trạng thái.
  * Tab Bảng xếp hạng: Leaderboard theo Vòng bảng (Điểm, Hiệu số).
  * Tab Kết quả & Sơ đồ: Các trận thi đấu Vòng bảng (Group) và Bracket (Single Elimination, Nhánh thắng/thua...).
* **Form input:** Không có.
* **Hành động chính:**
  * Đăng ký tham gia (Nếu giải ở trạng thái Open).
  * Chuyển tab.
  * Xem Live Score của từng trận.
* **Hành động phụ:** Link sang chi tiết VĐV.
* **Trạng thái nghiệp vụ:** Bracket không hiển thị đối thủ nếu các vòng trước chưa đánh xong.
* **Empty state:** Bảng xếp hạng trống, Giải đấu chưa có vòng thi đấu.
* **Loading state:** Không có (SSR).
* **Error state:** Không có.
* **Modal:** Không có.
* **API/service được gọi:** Kết nối trực tiếp SignalR Client (`/liveScoreHub`) để lắng nghe `GlobalUpdateScore` và `GlobalMatchEnded`.
* **Component tái sử dụng:**
  * `nav-tabs` (Tab Navigation).
  * `list-group` (Danh sách trận đấu trong Group).
  * Markdown Container (`rules-content`).
* **Responsive behavior:** Responsive Table (`table-responsive`), Dùng thẻ Flex với `overflow-auto` cho sơ đồ Bracket (Tránh vỡ giao diện trên Mobile).
* **Ảnh chụp cần tạo:** Sơ đồ Bracket trên Desktop (cần cuộn ngang), Danh sách Vòng bảng trên Mobile.

---

## 4. Màn hình: Bảng xếp hạng chung (Global Rankings)

* **Screen ID:** `PUB-GLOBAL-RANKING`
* **Tên:** Global Leaderboard
* **Route:** `/rankings`
* **File nguồn:** `Pages/Public/Rankings/Index.cshtml` (Dựa trên Sitemap)
* **Layout được sử dụng:** `_Layout.cshtml`
* **Người dùng:** Khán giả, VĐV.
* **Mục tiêu:** Xem Global Rating của toàn bộ cơ thủ.
* **Dữ liệu hiển thị:** Danh sách VĐV, Rating, Số trận đã đánh.
* **Hành động chính:** Click vào tên VĐV để xem chi tiết (`/Athletes/{id}`).
* **Responsive behavior:** Dùng table-responsive.
* **Ảnh chụp cần tạo:** Màn hình Ranking (Cần tối ưu phân trang hoặc cuộn vô hạn).
