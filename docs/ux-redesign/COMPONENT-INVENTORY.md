# COMPONENT-INVENTORY

Báo cáo này thống kê các UI Component đang được sử dụng trong dự án thông qua file `_Layout.cshtml`, CSS gốc và cấu trúc HTML trong các file `.cshtml`. Dự án hiện sử dụng **Bootstrap 5 (cục bộ)** làm nền tảng chính.

## 1. Layout & Khung sườn (Scaffolding)
* **Navbar (Thanh điều hướng):**
  * Class: `navbar navbar-expand-sm navbar-dark glass-navbar sticky-top`.
  * Có hiệu ứng Glassmorphism (`glass-navbar`).
  * Hỗ trợ nút Toggler trên Mobile.
  * Dropdown Menu cho phần Quản trị (Admin).
* **Container:** Dùng `<div class="container">` chuẩn của Bootstrap, không dùng `container-fluid`.
* **Footer:** Dùng border-top, text-muted, chứa các icon MXH.

## 2. Navigation Components
* **Tabs (`nav-tabs`):**
  * Dùng trong màn hình Public Tournament Details để chuyển giữa [Tổng quan / Bảng xếp hạng / Sơ đồ].
  * Dùng JavaScript mặc định của Bootstrap (data-bs-toggle="tab").
* **Breadcrumbs / Link điều hướng ngược:** 
  * Được thiết kế tĩnh thông qua thẻ `<a>` (Ví dụ: `&larr; Quay lại Trang chủ`). Không có component breadcrumb chính thống.

## 3. Data Display (Hiển thị dữ liệu)
* **Bảng dữ liệu (Data Table):**
  * Class: `table table-hover table-striped text-center align-middle`.
  * Bọc ngoài bởi `<div class="table-responsive">` để cuộn ngang trên điện thoại.
  * Header dùng `table-dark` hoặc `table-light`.
* **Card (Thẻ thông tin):**
  * Dùng cực kỳ phổ biến cho Dashboard Thống kê và Hiển thị Vòng bảng.
  * Có sử dụng `shadow-sm`, `border-primary/success/warning` để đánh dấu ngữ nghĩa.
* **Badge (Nhãn trạng thái):**
  * Thường dùng để hiển thị Trạng thái giải đấu, Trạng thái trận đấu.
  * Ví dụ: `<span class="badge bg-secondary match-status">`.

## 4. Forms & Actions
* **Nút bấm (Buttons):**
  * Cấu trúc: `btn btn-outline-success`, `btn-primary`, `btn-lg` (cho Match Control).
  * Đặc biệt có class tùy chỉnh `btn-neon` (trên Navbar).
  * Dùng thẻ `<form method="post">` bọc ngoài Button thay vì AJAX (Đặc trưng của Razor Pages).
* **Xác nhận (Confirmation):**
  * Dự án hoàn toàn KHÔNG dùng Modal Dialog cho việc Confirm. Toàn bộ sử dụng hàm `confirm('...')` của trình duyệt.
* **Biểu tượng (Icons):**
  * Sử dụng thư viện **Bootstrap Icons** (CDN).

## 5. Các Component đặc thù
* **Match Card (Thẻ Trận đấu):**
  * Nằm trong Bracket. Hiển thị Tên 2 người chơi, Điểm số (nằm trong `badge bg-dark rounded-pill`), Trạng thái trận. Kèm các nút điều hướng (Live / Control).
* **Score Display (Bảng điểm lớn):**
  * Hiển thị tỷ số bự trên màn hình Control bằng `display-1 fw-bold bg-light border rounded py-4`.
* **Alert (Thông báo hệ thống):**
  * Dùng `alert alert-success/danger alert-dismissible` để báo cáo thành công hoặc lỗi từ thao tác của Admin (thông qua TempData).

## Kết luận & Định hướng thay thế
* Dự án phụ thuộc rất nhiều vào HTML chuẩn và Bootstrap classes. Không dùng các thư viện UI JS nặng như React/Vue.
* Việc nâng cấp UI chỉ cần thay đổi **Theme/Design Tokens (CSS Variables)**, điều chỉnh cấu trúc grid và thay thế các JS mặc định (`confirm()`) bằng các Modal/Toast UI hiện đại hơn (như SweetAlert hoặc Bootstrap Modal) là đủ để tạo khác biệt mà không ảnh hưởng backend.
