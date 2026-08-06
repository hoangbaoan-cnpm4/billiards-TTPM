# CURRENT-DESIGN-SYSTEM

Tài liệu này tổng hợp các yếu tố giao diện và hệ thống thiết kế (Design System) đang được sử dụng trong codebase, chủ yếu nằm trong `wwwroot/css/site.css` và việc sử dụng các class Bootstrap.

## 1. CSS Framework
Dự án sử dụng **Bootstrap 5** (được lưu trữ local trong `wwwroot/lib/bootstrap`).
Các Utility Class của Bootstrap (`d-flex`, `justify-content-between`, `mb-3`, `text-center`...) được tận dụng triệt để trong toàn bộ các view `.cshtml` thay vì viết custom CSS.

## 2. Design Tokens (CSS Variables)
Được định nghĩa tại `:root` trong `site.css`, hệ thống đang áp dụng **Dark Mode Premium** làm mặc định (không có chức năng Light Mode).

### Colors (Màu sắc)
* **Background:** 
  * `--bg-color: #0f172a` (Xanh đen thẫm - Slate 900). Dùng cho `body`.
  * `--bg-secondary: #1e293b` (Slate 800). Dùng cho các thẻ `card`, bảng biểu.
* **Text:**
  * `--text-primary: #f8fafc` (Trắng hơi ngả xanh - Slate 50).
  * `--text-secondary: #94a3b8` (Xám nhạt - Slate 400).
* **Accent (Điểm nhấn chính):**
  * `--accent-color: #06b6d4` (Cyan 500). Dùng cho Link, viền Form khi Focus, và Nút nhấn Neon.
  * `--accent-hover: #0891b2` (Cyan 600).
* **Border:**
  * `--border-glass: rgba(255, 255, 255, 0.1)`. Được đè lên hầu hết các border của Bootstrap.

### Typography (Kiểu chữ)
* **Font Family:** `Inter` (Google Fonts). Bao phủ toàn bộ `body` và ghi đè `--bs-font-sans-serif` của Bootstrap.
* Kích thước và độ đậm (Weight) dựa theo tiêu chuẩn của Bootstrap (Ví dụ: `.display-1`, `.display-5`, `.fw-bold`).

## 3. UI Patterns & Custom Classes
Hệ thống có tự viết một số class đặc biệt mang phong cách "Cyber/Neon":
* **Glassmorphism:** 
  * `.glass-panel`, `.glass-navbar` sử dụng `backdrop-filter: blur(12px)` kết hợp background trong suốt `rgba()`.
* **Interactive Hover:** 
  * `.card-hover`: Hiệu ứng nổi lên (`translateY(-5px)`) và bóng đổ khi hover.
* **Neon Glow:**
  * `.btn-neon`: Nút bấm sáng lên (Box Shadow Neon) khi hover.
  * `--neon-glow: 0 0 10px rgba(6, 182, 212, 0.5), 0 0 20px rgba(6, 182, 212, 0.3)`.
* **Gradient Text:** 
  * `.text-gradient`: Gradient từ Cyan (`#38bdf8`) sang Indigo (`#818cf8`) dùng cho tên thương hiệu ở Navbar.

## 4. Responsive Behavior
* Dự án Mobile-first với Grid của Bootstrap.
* Trong `site.css` có `@media (max-width: 768px)` định nghĩa riêng các tối ưu Mobile:
  * `Hero Banner` thu nhỏ.
  * `.display-1` (dùng cho Tỷ số trận đấu) chuyển sang font size `15vw` để luôn vừa màn hình.
  * Tabs (`.nav-tabs`) chuyển sang dạng vuốt ngang ngang (Hide scrollbar).
  * Tắt hiệu ứng `card-hover` trên màn hình nhỏ để tăng độ mượt cảm ứng.
  * Bảng dữ liệu có thuộc tính `-webkit-overflow-scrolling: touch`.

## 5. Đánh giá Thiết kế hiện tại
Thiết kế hiện tại có tính thẩm mỹ khá cao (Dark mode tối giản kết hợp điểm nhấn Neon). Tuy nhiên, nó gặp một số hạn chế:
1. **Thiếu tính linh hoạt:** Việc ghi đè (override) `.bg-white`, `.table-dark` bằng các mã màu cứng trong `site.css` khiến Bootstrap không còn linh hoạt nếu sau này muốn bổ sung Light Mode.
2. **Khả năng tiếp cận (Accessibility - a11y):** Các text input (Form) trên nền tối (`--bg-secondary`) với border mờ (`--border-glass`) có thể khó nhìn dưới môi trường ánh sáng mạnh (ví dụ: dùng điện thoại chấm điểm ở không gian mở).
