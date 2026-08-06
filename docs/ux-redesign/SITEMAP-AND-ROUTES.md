# SITEMAP-AND-ROUTES

Dựa vào cấu trúc thư mục `Pages` và các cấu hình `@page` directive trong Razor Pages của dự án, dưới đây là bản đồ trang (Sitemap) và hệ thống Route hiện tại.

## 1. Phân vùng Public (Dành cho Khách / Khán giả / VĐV)
*Không yêu cầu đăng nhập*

| Route Path | View / Page File | Chức năng chính |
| :--- | :--- | :--- |
| `/` | `Pages/Index.cshtml` | Trang chủ (Landing / Dashboard public). Liệt kê giải đang diễn ra. |
| `/rankings` | `Pages/Public/Rankings/Index.cshtml` | Bảng xếp hạng Global Rating toàn hệ thống. |
| `/tournaments/{slug}` | `Pages/Public/Tournaments/Details.cshtml` | Chi tiết một giải đấu (Thông tin, danh sách tham gia, lịch, bracket, v.v...). |
| `/tournaments/{slug}/register` | `Pages/Public/Tournaments/Register.cshtml` | Form đăng ký tham gia giải đấu dành cho VĐV. |
| `/Athletes/{id:guid}` | `Pages/Public/Athletes/Details.cshtml` | Hồ sơ chi tiết của một VĐV (Lịch sử đấu, thống kê rating). |
| `/matches/{id:int}/live` | `Pages/Public/Matches/Live.cshtml` | Màn hình xem diễn biến trực tiếp (Live Score) của một trận đấu. |
| `/Privacy` | `Pages/Privacy.cshtml` | Chính sách bảo mật. |

## 2. Phân vùng Management (Quản trị hệ thống)
*Yêu cầu đăng nhập (AuthorizeFolder("/Management"))*

| Route Path | View / Page File | Chức năng chính |
| :--- | :--- | :--- |
| `/Management` | `Pages/Management/Index.cshtml` | Dashboard quản trị tổng quan. |
| **Tournaments (Giải đấu)** | | |
| `/management/tournaments` | `Pages/Management/Tournaments/Index.cshtml` | Danh sách các giải đấu. |
| `/management/tournaments/create` | `Pages/Management/Tournaments/Create.cshtml` | Tạo giải đấu mới. |
| `/management/tournaments/{id:int}` | `Pages/Management/Tournaments/Details.cshtml` | Tổng quan một giải đấu (Dashboard của giải). |
| `/management/tournaments/{id:int}/edit` | `Pages/Management/Tournaments/Edit.cshtml` | Sửa thông tin chung giải đấu. |
| `/management/tournaments/{id:int}/registrations`| `Pages/Management/Tournaments/Registrations.cshtml` | Quản lý, duyệt đơn đăng ký tham gia giải. |
| `/management/tournaments/{id:int}/tiers` | `Pages/Management/Tournaments/Tiers.cshtml` | Cấu hình và chia Tier cho VĐV trong giải. |
| `/management/tournaments/{id:int}/handicaps` | `Pages/Management/Tournaments/Handicaps.cshtml`| Cấu hình ma trận số ván chấp (Handicap) giữa các Tier. |
| `/management/tournaments/{id:int}/stages` | `Pages/Management/Tournaments/Stages.cshtml` | Cấu hình các giai đoạn thi đấu (Vòng bảng, Loại trực tiếp). |
| `/management/tournaments/{id:int}/groups` | `Pages/Management/Tournaments/Groups.cshtml` | Chia bảng đấu. |
| `/management/tournaments/{id:int}/bracket` | `Pages/Management/Tournaments/Bracket.cshtml` | Quản lý sơ đồ Bracket (Cây thi đấu). |
| **Athletes (Vận động viên)** | | |
| `/Management/Athletes` | `Pages/Management/Athletes/Index.cshtml` | Danh sách toàn bộ VĐV. |
| `/Management/Athletes/Merge/{id:guid}` | `Pages/Management/Athletes/Merge.cshtml` | (Route thực tế: `/{id:guid}` trong thư mục Athletes). Màn hình gộp hồ sơ VĐV bị trùng. |
| **Matches (Trận đấu)** | | |
| `/management/matches/{id:int}/control` | `Pages/Management/Matches/Control.cshtml` | Bảng điều khiển tỷ số trận đấu dành cho Trọng tài. *Lưu ý: Mặc dù nằm trong /Management, route này được cấu hình AllowAnonymous trong `Program.cs`.* |
| **Accounts & Audit (Tài khoản & Hệ thống)** | | |
| `/management/accounts` | `Pages/Management/Accounts/Index.cshtml` | Danh sách tài khoản quản trị. |
| `/management/accounts/create` | `Pages/Management/Accounts/Create.cshtml` | Tạo tài khoản quản trị mới. |
| `/management/accounts/reset-password/{id}` | `Pages/Management/Accounts/ResetPassword.cshtml`| Đặt lại mật khẩu tài khoản. |
| `/Management/Audit` | `Pages/Management/Audit/Index.cshtml` | Xem lịch sử các thao tác thay đổi dữ liệu (Audit Log). |

## 3. Phân vùng Authentication (Xác thực)
*Hỗ trợ thao tác của hệ thống, không có giao diện chính thức cho Guest*

| Route Path | View / Page File | Chức năng chính |
| :--- | :--- | :--- |
| `/account/login` | `Pages/Account/Login.cshtml` | Đăng nhập hệ thống quản trị. |
| `/account/logout` | `Pages/Account/Logout.cshtml` | Đăng xuất (thường là POST method). |

## 4. API Endpoints
*Dự án chủ yếu dùng mô hình Server-side rendering với Razor Pages, một số tương tác Real-time / AJAX nhỏ được hỗ trợ qua:*
* SignalR Hub: `/hubs/livescore` (Cập nhật tỷ số real-time).
* Health Check: `/healthz`.
