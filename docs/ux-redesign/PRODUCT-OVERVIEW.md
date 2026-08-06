# PRODUCT-OVERVIEW

## 1. Giới thiệu sản phẩm
**Billiards TTPM** là một hệ thống web nội bộ (Web Application) phục vụ cho việc tổ chức, quản lý và theo dõi các giải đấu Billiards (Pool 8 bi, 9 bi và 10 bi) trong nội bộ công ty. 
Sản phẩm được thiết kế với tiêu chí gọn nhẹ, dễ vận hành trên nền tảng Windows Server + IIS, có khả năng tự động hóa việc tính toán xếp hạng (Global Rating), chia nhóm năng lực (Tier), và thiết lập số ván chấp (Handicap) nhằm tạo ra sự công bằng trong thi đấu giữa các vận động viên nội bộ.

## 2. Kiến trúc & Công nghệ cốt lõi
Hệ thống sử dụng kiến trúc Monolithic (một ứng dụng duy nhất) theo yêu cầu bắt buộc:
* **Backend:** ASP.NET Core 10 (Razor Pages), .NET 10 LTS.
* **Database:** SQLite (chạy chế độ WAL).
* **ORM:** Entity Framework Core 10.
* **Frontend:** Razor Pages kết hợp HTML/CSS/JS thuần, dùng Bootstrap 5 (lưu cục bộ).
* **Real-time (Live Score):** SignalR cho phép cập nhật tỷ số trực tiếp.
* **Xác thực (Authentication):** ASP.NET Core Identity (Sử dụng Cookie, không dùng Role, tất cả tài khoản quản trị đều có quyền ngang nhau).

## 3. Các thành phần chức năng chính

### 3.1. Quản lý Vận động viên & Global Rating
* **Quản lý hồ sơ:** Lưu trữ danh sách vận động viên dùng chung toàn hệ thống. Vận động viên không cần tạo tài khoản đăng nhập (chỉ có Ban tổ chức mới có tài khoản).
* **Cơ chế Global Rating (ELO-based):** Hệ thống duy trì một điểm xếp hạng (Rating) duy nhất (bắt đầu từ 1000). Điểm này biến động sau mỗi trận đấu chính thức dựa trên số ván thắng/thua thực tế (không tính điểm chấp).
* **Tính năng Hỗ trợ dữ liệu:** Chuẩn hóa tên tự động (chuẩn Unicode, bỏ khoảng trắng thừa), nhận diện tên gần giống (sử dụng thuật toán Levenshtein) và hỗ trợ gộp hồ sơ (Merge) nếu xảy ra trùng lặp.

### 3.2. Quản lý Giải đấu & Đăng ký
* **Vòng đời giải đấu:** Draft → RegistrationOpen → RegistrationClosed → SetupLocked → InProgress → Completed (hoặc Cancelled / Archived).
* **Đăng ký tham gia:** Khách (VĐV) có thể đăng ký trực tuyến bằng tên mà không cần tài khoản. Quản trị viên sẽ duyệt/từ chối hoặc đưa vào danh sách chờ.
* **Cấu hình chia Tier & Handicap:** Sau khi chốt danh sách, hệ thống sẽ chụp "Rating Snapshot" của người chơi. Dựa vào đó, người chơi được chia vào các Tier. Mỗi giải đấu quy định một "Ma trận chấp" giữa các Tier.

### 3.3. Tổ chức thi đấu & Bracket
* **Hỗ trợ nhiều thể thức:** Vòng tròn (Round Robin), Loại trực tiếp (Single Elimination), Nhánh thắng/thua (Double Elimination), Vòng bảng kết hợp Loại trực tiếp.
* **Chia bảng thông minh:** Tự động chia bảng kiểu hình rắn (Snake seeding), phân bổ đều các Tier và xáo trộn hợp lý (Random seeding) để cân bằng điểm Rating trung bình giữa các bảng.
* **Cây thi đấu (Bracket):** Tự động sinh sơ đồ loại trực tiếp (kích thước lũy thừa của 2), xếp chỗ người vượt qua vòng bảng vào các hạt giống phù hợp.

### 3.4. Vận hành & Cập nhật tỷ số (Live)
* **Ghi nhận tỷ số (Control):** Cho phép trọng tài hoặc VĐV nhập tỷ số theo từng rack thông qua một trang điều khiển riêng được thiết kế cho màn hình điện thoại (Mobile-friendly).
* **Live Score:** Trạng thái ván đấu, tỷ số hiện tại được truyền tới trang hiển thị cho khán giả xem theo thời gian thực (SignalR).

## 4. Phân quyền và Bảo mật
* Chỉ có một lớp tài khoản: **Tài khoản vận hành (Admin)**. Toàn quyền truy cập mọi tính năng ở phần `/Management`.
* **Khách / Vận động viên:** Không cần đăng nhập, chỉ truy cập các trang công khai (`/Public`) để xem lịch, bracket, bảng xếp hạng và đăng ký giải.
* Mọi thao tác thay đổi dữ liệu của Admin đều được ghi vào Audit Log.
* Có tính năng tài khoản khởi tạo (Bootstrap Admin) được đọc từ biến môi trường `BOOTSTRAP_ADMIN_USERNAME` và `BOOTSTRAP_ADMIN_PASSWORD` trong lần chạy đầu tiên.

## 5. Kết luận hướng tới Redesign UI/UX
Sản phẩm tập trung giải quyết bài toán cốt lõi là tự động hóa các luật tính điểm/chấp phức tạp của nội bộ công ty. Việc Redesign cần chú trọng:
1. **Trải nghiệm thao tác trên Desktop của Admin** (màn hình Management, Cấu hình giải, Phê duyệt).
2. **Trải nghiệm Mobile của Trọng tài/Người chơi** (màn hình Live Score Control).
3. **Trải nghiệm Khán giả** (màn hình Bracket, Bảng xếp hạng, Đăng ký giải). 
Giao diện không cần phục vụ đa nền tảng phức tạp, nhưng phải chuyên nghiệp, dễ nhìn, hiển thị tốt thông tin cấu trúc phức tạp (như Bracket hay Ma trận).
