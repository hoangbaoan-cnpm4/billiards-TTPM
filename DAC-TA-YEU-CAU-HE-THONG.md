# ĐẶC TẢ YÊU CẦU VÀ KẾ HOẠCH TRIỂN KHAI HỆ THỐNG GIẢI POOL NỘI BỘ

**Phiên bản:** 1.0  
**Ngày chốt yêu cầu:** 30/07/2026  
**Trạng thái:** Sẵn sàng bàn giao phát triển  
**Nền tảng triển khai:** Windows Server + IIS

---

## 1. Mục đích tài liệu

Tài liệu này là nguồn yêu cầu chính thức duy nhất cho phiên bản 1 của hệ thống tổ chức giải Pool nội bộ. Đội phát triển phải có thể phân tích, thiết kế, lập trình, kiểm thử và triển khai dựa hoàn toàn vào tài liệu này mà không cần yêu cầu chủ sản phẩm mô tả thêm nghiệp vụ.

Khi có khác biệt giữa mã nguồn và tài liệu, tài liệu này được xem là yêu cầu đúng cho đến khi có phiên bản tài liệu mới được phê duyệt.

---

## 2. Mục tiêu sản phẩm

Xây dựng một web app nhẹ, dễ vận hành trên một máy Windows Server có IIS, phục vụ việc tổ chức các giải Pool 8 bi, 9 bi và 10 bi trong nội bộ công ty.

Hệ thống phải giải quyết đầy đủ các nhu cầu sau:

1. Lưu một danh sách vận động viên dùng chung cho toàn hệ thống.
2. Vận động viên chỉ cần cung cấp tên, không cần tài khoản, email hoặc số điện thoại.
3. Phát hiện và xử lý tên trùng hoặc gần giống.
4. Duy trì một bảng xếp hạng Global Rating xuyên suốt tất cả giải đấu lịch sử.
5. Dùng Global Rating để chia tier và chia bảng cân bằng.
6. Cho phép mỗi giải quy định số rack chấp giữa các tier.
7. Quản lý đăng ký, vòng bảng, vòng loại trực tiếp, lịch và kết quả.
8. Nhập tỷ số theo từng rack trên điện thoại.
9. Công khai lịch, kết quả, bảng đấu, bracket và bảng xếp hạng.
10. Chạy ổn định với tài nguyên thấp, sao lưu đơn giản và dễ triển khai trên IIS.

---

## 3. Các quyết định phạm vi đã chốt

### 3.1. Tài khoản và người dùng

- Dùng RBAC với ba role: `Admin`, `Referee`, `Viewer`.
- `Admin` quản trị cấu hình, tài khoản, giải đấu và có quyền mở lại kết quả.
- `Referee` được điều hành các trận đấu và xác nhận kết quả trong phạm vi được cấp.
- `Viewer` chỉ được xem, không có quyền thay đổi dữ liệu nghiệp vụ.
- Vận động viên không có tài khoản đăng nhập.
- Khách xem thông tin công khai không cần đăng nhập.

### 3.2. Nội dung thi đấu

- Chỉ hỗ trợ Pool 8 bi, Pool 9 bi và Pool 10 bi.
- Phiên bản Production V1 hỗ trợ `Singles` và `Doubles`.
- `Doubles` luôn có `IsRated = false`; không tạo `RatingTransaction` cho thành viên đội đôi.
- Không hỗ trợ `Team` trong phiên bản 1.

### 3.3. Rating và tier

- Chỉ có một Global Rating dùng chung cho cả 8 bi, 9 bi và 10 bi.
- Không có rating riêng từng nội dung.
- Tier được xác định từ Global Rating tại thời điểm chốt danh sách giải.
- Tier của một vận động viên được khóa trong suốt giải.
- Điểm chấp được xác định từ cặp tier, không tính trực tiếp từ chênh lệch rating.

### 3.4. Các chức năng không xây dựng

- Không quản lý địa điểm hoặc bàn thi đấu.
- Không check-in vận động viên.
- Không gọi trận.
- Không có chế độ trình chiếu TV.
- Không gửi email, SMS, Teams hoặc Slack.
- Không có thanh toán trực tuyến.
- Không ghi từng bi hoặc từng cú đánh.
- Không phân tích video.
- Không có rating riêng theo mùa hoặc nội dung.
- Không có ứng dụng mobile native.
- Không hỗ trợ nhiều công ty trên cùng một hệ thống.

---

## 4. Thuật ngữ

| Thuật ngữ | Ý nghĩa |
|---|---|
| Vận động viên | Hồ sơ người chơi, không phải tài khoản đăng nhập |
| Tài khoản vận hành | Tài khoản được đăng nhập và có toàn quyền quản lý hệ thống |
| Global Rating | Điểm năng lực duy nhất của vận động viên trên toàn hệ thống |
| Tier | Nhóm năng lực trong một giải; Tier 1 mạnh nhất, số tier càng lớn càng yếu |
| Rack | Một ván Pool; đơn vị điểm cơ bản của trận đấu |
| Race | Số điểm tổng một vận động viên cần đạt để thắng trận |
| Điểm chấp | Số rack được cộng sẵn cho người ở tier thấp hơn |
| Rack thực tế | Rack giành được bằng thi đấu, không bao gồm điểm chấp |
| Tổng tỷ số | Điểm chấp cộng với rack thực tế |
| Vòng bảng | Các vận động viên trong một bảng thi đấu vòng tròn |
| Bracket | Sơ đồ nhánh loại trực tiếp |
| Rating snapshot | Global Rating được chụp và lưu tại thời điểm chốt danh sách giải |
| Trận chính thức | Trận đã xác nhận, kết thúc bình thường và được cấu hình tính rating |

---

## 5. Kiến trúc kỹ thuật bắt buộc

### 5.1. Stack

| Thành phần | Công nghệ bắt buộc |
|---|---|
| Runtime | .NET 10 LTS, bản patch mới nhất |
| Web framework | ASP.NET Core Razor Pages |
| Giao diện | Bootstrap 5 lưu cục bộ + CSS riêng + JavaScript thuần |
| Truy cập dữ liệu | Entity Framework Core 10 |
| Cơ sở dữ liệu | SQLite |
| Đăng nhập | ASP.NET Core Identity, không dùng roles |
| Kiểm thử | xUnit |
| Web server | IIS, ASP.NET Core Hosting Bundle, in-process |

### 5.2. Nguyên tắc kiến trúc

- Một web application duy nhất.
- Một database SQLite duy nhất.
- Một IIS Application Pool với đúng một worker process.
- Không tách frontend và backend thành hai ứng dụng.
- Không yêu cầu Node.js trên production.
- Không sử dụng Docker, Redis, message queue hoặc background service riêng.
- Không xây dựng REST API tổng quát. Chỉ tạo các JSON endpoint nhỏ cho polling tỷ số và thao tác giao diện cần thiết.
- Nghiệp vụ phải nằm trong service, không viết trực tiếp toàn bộ trong PageModel.
- Mọi ngày giờ lưu trong database ở UTC; giao diện nhập và hiển thị theo múi giờ `Asia/Bangkok`.
- Không dùng `decimal` cho rating; dùng `double` trong database và hiển thị làm tròn số nguyên.

### 5.3. Cấu trúc solution

```text
Billards-TTPM/
├── src/
│   └── Billiards.Web/
│       ├── Data/
│       │   ├── AppDbContext.cs
│       │   ├── Configurations/
│       │   └── Migrations/
│       ├── Domain/
│       │   ├── Entities/
│       │   ├── Enums/
│       │   └── ValueObjects/
│       ├── Features/
│       │   ├── Athletes/
│       │   ├── Rankings/
│       │   ├── Tournaments/
│       │   ├── Registrations/
│       │   ├── Tiering/
│       │   ├── Draws/
│       │   ├── Matches/
│       │   └── Reports/
│       ├── Services/
│       ├── Pages/
│       │   ├── Account/
│       │   ├── Management/
│       │   └── Public/
│       ├── wwwroot/
│       ├── Program.cs
│       └── appsettings.json
├── tests/
│   └── Billiards.Tests/
├── deploy/
└── Billiards.sln
```

Không tách thêm các project Domain/Application/Infrastructure trong phiên bản 1.

---

## 6. Tài khoản vận hành và xác thực

### AUTH-01: Đăng nhập

- Đăng nhập bằng tên tài khoản và mật khẩu.
- Không cho phép tự đăng ký tài khoản.
- Không yêu cầu email.
- Sau khi đăng nhập thành công, chuyển đến dashboard quản lý.
- Sau khi đăng xuất, toàn bộ trang `/management` phải yêu cầu đăng nhập lại.

### AUTH-02: Quyền truy cập

- Tất cả tài khoản đang hoạt động có cùng quyền.
- Mọi trang quản lý dùng chính sách `AuthenticatedUser` duy nhất.
- Không tạo role hoặc permission trong mã nguồn và database.
- Trang public cho phép truy cập ẩn danh.

### AUTH-03: Quản lý tài khoản

Tài khoản vận hành có thể:

- Xem danh sách tài khoản.
- Tạo tài khoản mới.
- Đổi tên hiển thị.
- Đặt lại mật khẩu cho tài khoản khác.
- Đổi mật khẩu của chính mình.
- Khóa hoặc mở khóa tài khoản.

Ràng buộc:

- Không được khóa tài khoản đang đăng nhập của chính mình.
- Không được khóa tài khoản hoạt động cuối cùng.
- Không xóa cứng tài khoản đã có audit log.
- Mọi thao tác tạo, khóa và đặt lại mật khẩu phải được ghi audit log; không ghi mật khẩu vào log.

### AUTH-04: Bảo mật phiên đăng nhập

- Dùng cookie authentication của ASP.NET Core Identity.
- Cookie phải có `HttpOnly=true`, `SecurePolicy=Always`, `SameSite=Lax` trên production.
- Sliding expiration 8 giờ.
- Khóa 15 phút sau 5 lần nhập sai liên tiếp.
- Tất cả form thay đổi dữ liệu phải kiểm tra anti-forgery token.
- Không lưu mật khẩu rõ trong mã nguồn, log hoặc source control.

### AUTH-05: Tài khoản khởi tạo

- Lần chạy đầu cho phép tạo tài khoản từ hai biến môi trường `BOOTSTRAP_ADMIN_USERNAME` và `BOOTSTRAP_ADMIN_PASSWORD` nếu database chưa có tài khoản.
- Sau khi tạo thành công, ứng dụng không dùng lại hai biến này.
- Tài liệu triển khai phải yêu cầu xóa hai biến sau lần đăng nhập đầu tiên.

---

## 7. Quản lý vận động viên

### ATH-01: Dữ liệu hồ sơ

Mỗi vận động viên có:

- ID dạng GUID.
- Tên hiển thị bắt buộc, dài từ 2 đến 100 ký tự.
- Tên chuẩn hóa.
- Tên tìm kiếm không dấu.
- Khóa tên nội bộ duy nhất.
- Global Rating, mặc định 1000.
- Số trận đã tính rating, mặc định 0.
- Trạng thái người mới khi số trận rating nhỏ hơn 10.
- Trạng thái hoạt động.
- Ngày tạo và ngày cập nhật.

Không thêm các trường email, số điện thoại, ngày sinh, giới tính hoặc mã nhân viên.

### ATH-02: Chuẩn hóa tên

Hàm chuẩn hóa phải thực hiện theo đúng thứ tự:

1. Chuẩn hóa Unicode về Form C.
2. Trim khoảng trắng đầu và cuối.
3. Thay mọi chuỗi khoảng trắng liên tiếp bằng một dấu cách.
4. Chuyển về chữ thường invariant để tạo `NormalizedName`.
5. Bỏ dấu Unicode và đổi `đ` thành `d` để tạo `SearchName`.

Ví dụ sau phải được phát hiện là cùng tên chuẩn hóa:

```text
" Nguyễn  Văn An "
"nguyễn văn an"
"NGUYỄN VĂN AN"
```

Tên `Nguyen Van An` phải xuất hiện trong danh sách cảnh báo gần giống với `Nguyễn Văn An`.

### ATH-03: Kiểm tra trùng

Khi thêm vận động viên:

- Nếu `NormalizedName` trùng hoàn toàn, mặc định không tạo mới.
- Nếu `SearchName` trùng nhưng `NormalizedName` khác, hiển thị cảnh báo.
- Hiển thị các hồ sơ có tên gần giống, Global Rating, số trận và ba giải gần nhất.
- Cho phép chọn hồ sơ cũ.
- Cho phép tài khoản vận hành xác nhận tạo người khác cùng tên.
- Khi xác nhận cùng tên, `InternalNameKey` được thêm hậu tố nội bộ nhưng tên hiển thị không thay đổi.

### ATH-04: Tìm kiếm tên gần giống

- Tìm theo `NormalizedName` và `SearchName` trước.
- Sau đó tính độ tương đồng Levenshtein trên `SearchName`.
- Hiển thị tối đa 10 ứng viên có độ tương đồng từ 85% trở lên.
- Không tự động gộp dựa trên độ tương đồng.

### ATH-05: Sửa và ẩn hồ sơ

- Cho phép sửa tên.
- Tên cũ được lưu vào `AthleteAliases`.
- Đổi tên không làm thay đổi ID, rating hoặc lịch sử.
- Vận động viên đã có lịch sử không được xóa cứng.
- Vận động viên bị ẩn không xuất hiện mặc định trong form chọn người, nhưng lịch sử công khai cũ vẫn giữ nguyên.

### ATH-06: Gộp hồ sơ

Màn hình gộp yêu cầu chọn:

- Hồ sơ đích được giữ lại.
- Hồ sơ nguồn bị gộp.
- Lý do gộp.

Khi gộp phải thực hiện trong một transaction:

1. Chuyển toàn bộ đăng ký, trận, giao dịch rating và alias sang hồ sơ đích.
2. Phát hiện và chặn nếu hai hồ sơ cùng có mặt trong một giải hoặc cùng một trận mà việc gộp gây dữ liệu không hợp lệ.
3. Tính lại Global Rating từ lịch sử nếu cần.
4. Đánh dấu hồ sơ nguồn là `Merged`, không xóa cứng.
5. Lưu audit log đầy đủ.

---

## 8. Đăng ký tham gia giải

### REG-01: Form đăng ký public

- Chỉ hiển thị khi giải ở trạng thái `RegistrationOpen`.
- Form chỉ có một trường bắt buộc: họ tên.
- Không yêu cầu tài khoản, email, số điện thoại hoặc CAPTCHA trong phiên bản 1.
- Sau khi gửi, tạo một `RegistrationRequest` trạng thái `Pending`.
- Không tự động tạo Athlete từ form public.
- Nếu cùng một tên đã có yêu cầu Pending hoặc đã được duyệt trong giải, không tạo yêu cầu thứ hai và hiển thị thông báo phù hợp.
- Trang cảm ơn không cam kết đăng ký đã được duyệt.
- Giới hạn tối đa 10 lần gửi từ cùng một địa chỉ IP trong một giờ; vượt giới hạn trả HTTP 429.

### REG-02: Duyệt đăng ký

Màn hình duyệt phải:

- Hiển thị tên được nhập.
- Hiển thị kết quả trùng chính xác và gần giống.
- Cho phép chọn một Athlete có sẵn.
- Cho phép tạo Athlete mới.
- Cho phép từ chối yêu cầu.
- Cho phép chuyển sang danh sách chờ.

Khi duyệt:

- Tạo `TournamentEntrant` liên kết với Athlete.
- Không cho một Athlete có hai `TournamentEntrant` trong cùng giải.
- Đánh dấu RegistrationRequest là `Approved`.
- Lưu tài khoản và thời gian duyệt.

### REG-03: Thêm trực tiếp

- Tài khoản vận hành có thể thêm vận động viên trực tiếp vào giải.
- Quy trình kiểm tra trùng giống ATH-03.
- Bản ghi được tạo ở trạng thái `Approved`.

### REG-04: Chốt danh sách

Khi đóng đăng ký:

- Không nhận yêu cầu public mới.
- Vẫn cho tài khoản vận hành xử lý các yêu cầu Pending.
- Chuyển giải từ `RegistrationOpen` sang `RegistrationClosed`.

Khi chốt danh sách:

- Không được còn yêu cầu Pending.
- Phải có ít nhất 2 vận động viên Approved.
- Chụp Global Rating và số trận rating vào từng TournamentEntrant.
- Tính tier đề xuất.
- Ghi `EntrantsLockedAtUtc`; giải vẫn ở trạng thái `RegistrationClosed` để tiếp tục cấu hình tier, bảng và bracket.
- Sau khi đã chốt, muốn thêm hoặc bỏ entrant phải dùng thao tác “Mở khóa danh sách”, nhập lý do và xóa các cấu hình bảng/bracket chưa thi đấu bị ảnh hưởng.

---

## 9. Global Rating

### RANK-01: Nguyên tắc

- Mỗi vận động viên có một Global Rating duy nhất.
- Rating ban đầu là 1000.
- Rating là số nguyên khi hiển thị và lưu kết quả sau mỗi giao dịch.
- Rating được tính từ tất cả trận chính thức của Pool 8 bi, 9 bi và 10 bi.
- Không reset theo mùa hoặc theo năm.
- Bảng xếp hạng mặc định sắp xếp Global Rating giảm dần.

### RANK-02: Trận được tính rating

Một trận chỉ được tính khi đồng thời thỏa mãn:

- Giải có `IsRated=true`.
- Trận có `IsRated=true`.
- Trạng thái trận là `Confirmed`.
- Kết quả là `Normal`.
- Có ít nhất một rack thực tế.

Không tính rating cho Walkover, NoShow, Forfeit, Disqualified, Cancelled hoặc trận đang tranh chấp.

### RANK-03: Công thức rating bắt buộc

Ký hiệu:

- `RA`, `RB`: rating trước trận của A và B.
- `WA`, `WB`: số rack thực tế A và B thắng, không tính điểm chấp.
- `N = WA + WB`.
- `EA`: xác suất A thắng một rack.

```text
EA = 1 / (1 + 10 ^ ((RB - RA) / 400))
EB = 1 - EA
```

Hệ số:

```text
K = 8 nếu A hoặc B có RatedMatchCount < 10
K = 4 trong các trường hợp còn lại
```

Biến động rating:

```text
RawDeltaA = K × (WA - N × EA)
DeltaA = làm tròn RawDeltaA về số nguyên, MidpointRounding.AwayFromZero
DeltaA = giới hạn trong đoạn [-32, 32]
DeltaB = -DeltaA
```

Sau trận:

```text
NewRA = RA + DeltaA
NewRB = RB + DeltaB
```

Điểm chấp không được đưa vào `WA`, `WB` hoặc `N`.

Ví dụ trận chạm 7, B được chấp 2:

```text
Điểm chấp: A 0, B 2
Rack thực tế: A 6, B 5
Tổng tỷ số: A 6, B 7
Người thắng trận: B
Dữ liệu rating: A thắng 6 rack, B thắng 5 rack
```

Rating phản ánh năng lực rack thực tế; kết quả tổng quyết định người đi tiếp trong giải.

### RANK-04: Giao dịch rating

- Mỗi trận tạo đúng hai RatingTransaction, một cho mỗi vận động viên.
- Lưu rating trước, delta, rating sau, WA/WB, K và phiên bản công thức.
- `FormulaVersion` của công thức trên là `ELO_RACK_V1`.
- Không cho sửa trực tiếp Global Rating.
- Nếu cần điều chỉnh đặc biệt, tạo `ManualAdjustment` có lý do và audit log.
- Tổng delta của hai vận động viên trong một trận luôn bằng 0.

### RANK-05: Sửa kết quả lịch sử

Khi mở lại hoặc sửa một trận đã tính rating:

1. Chặn thao tác nếu chưa nhập lý do.
2. Hủy các RatingTransaction từ thời điểm trận đó trở đi.
3. Đưa rating các vận động viên liên quan về trạng thái trước trận.
4. Tính lại toàn bộ trận chính thức sau đó theo `ConfirmedAt`, rồi theo Match ID để đảm bảo thứ tự ổn định.
5. Cập nhật Global Rating và RatedMatchCount.
6. Lưu audit log.

Việc tính lại phải chạy trong transaction và không cho sửa kết quả khác đồng thời.

### RANK-06: Xếp hạng khi bằng rating

Thứ tự bảng xếp hạng toàn hệ thống:

1. Global Rating giảm dần.
2. RatedMatchCount giảm dần.
3. Tổng trận thắng chính thức giảm dần.
4. Ngày có trận gần nhất mới hơn trước.
5. Tên tăng dần.
6. Athlete ID tăng dần để đảm bảo kết quả ổn định.

---

## 10. Quản lý giải đấu

### TOUR-01: Thông tin giải

Trường dữ liệu bắt buộc:

- Tên giải, 3–150 ký tự.
- Slug duy nhất.
- Nội dung: `Pool8`, `Pool9` hoặc `Pool10`.
- Mô tả ngắn.
- Điều lệ dạng văn bản thuần, giữ xuống dòng.
- Thời gian mở và đóng đăng ký.
- Ngày dự kiến bắt đầu và kết thúc.
- Số người tối đa; để trống nghĩa là không giới hạn.
- Có tính rating hay không, mặc định có.
- Số tier, mặc định 4, cho phép từ 2 đến 8.
- Phương pháp chia tier.
- Thể thức.

### TOUR-02: Trạng thái

```text
Draft
  └── RegistrationOpen
        └── RegistrationClosed
              └── SetupLocked
                    └── InProgress
                          └── Completed

Draft/RegistrationOpen/RegistrationClosed/SetupLocked
  └── Cancelled

Completed
  └── Archived
```

Quyền thao tác theo trạng thái:

| Trạng thái | Thao tác chính |
|---|---|
| Draft | Sửa toàn bộ cấu hình, chưa nhận đăng ký public |
| RegistrationOpen | Nhận đăng ký, sửa thông tin không ảnh hưởng cấu trúc |
| RegistrationClosed | Xử lý đăng ký còn lại, chia tier và cấu hình giải |
| SetupLocked | Tier, bảng, bracket và luật chấp đã khóa |
| InProgress | Nhập kết quả; chỉ sửa cấu hình có kiểm soát |
| Completed | Chỉ xem, báo cáo và mở lại bằng thao tác đặc biệt |
| Archived | Chỉ xem |
| Cancelled | Không thi đấu, chỉ xem lịch sử |

### TOUR-03: Sao chép giải

Cho phép sao chép:

- Nội dung.
- Điều lệ.
- Các giai đoạn và race.
- Quy tắc Pool.
- Số tier và phương pháp chia tier.
- Ma trận chấp.
- Tiêu chí xếp hạng vòng bảng.

Không sao chép người đăng ký, trận, kết quả hoặc rating snapshot.

### TOUR-04: Xóa giải

- Chỉ được xóa cứng giải Draft chưa có RegistrationRequest.
- Các giải khác chỉ được Cancel hoặc Archive.
- Mọi thao tác phải có xác nhận và audit log.

---

## 11. Giai đoạn và luật Pool

### STAGE-01: Loại giai đoạn

Phiên bản 1 hỗ trợ:

- `RoundRobin`: vòng tròn toàn giải hoặc theo bảng.
- `SingleElimination`: loại trực tiếp.
- `DoubleElimination`: nhánh thắng - nhánh thua.
- `League`: giải League.
- `SwissSystem`: hệ Thụy Sĩ.
- `GroupToSingleElimination`: vòng bảng rồi loại trực tiếp.

Một giải `GroupToSingleElimination` phải có ít nhất hai stage:

1. RoundRobin.
2. SingleElimination.

### STAGE-02: Cấu hình stage

- Tên.
- Thứ tự.
- Loại stage.
- Race, số nguyên từ 1 đến 99.
- Số bảng nếu là vòng bảng.
- Số người đi tiếp mỗi bảng.
- Thời gian dự kiến mỗi trận, đơn vị phút, chỉ dùng để hiển thị.
- Có dùng ma trận chấp mặc định của giải không.
- Cấu hình điểm số (Custom Pointing Rules): Điểm cho trận thắng, hòa, thua và xử thắng (Walkover).
- Luật phá vỡ hòa (Tie-breaker rules): Hiệu số ván (Game Difference), Đối đầu trực tiếp (Head-to-Head), Tổng ván thắng (Games Won).
- Trận tranh hạng ba (HasThirdPlaceMatch) cho loại trực tiếp.

### STAGE-03: Luật Pool

Mỗi giải lưu các trường:

- Kiểu phá: `AlternateBreak`, `WinnerBreak`, `LoserBreak`.
- Xác định người phá đầu: `Lag`, `Random`, `Manual`.
- Shot clock giây, có thể để trống.
- Số lần extension mỗi rack, có thể để trống.
- Nội dung điều lệ chi tiết dạng văn bản.

Ứng dụng chỉ lưu và hiển thị luật. Ứng dụng không tự phán lỗi hoặc phân tích đường bi.

---

## 12. Chia tier

### TIER-01: Quy ước

- Tier 1 là nhóm mạnh nhất.
- Số tier tăng dần nghĩa là năng lực thấp hơn.
- Tier chỉ tồn tại trong phạm vi một giải.
- `Global Rating` hiện tại của Athlete không được dùng trực tiếp sau khi giải đã chốt; phải dùng `RatingSnapshot` trong TournamentEntrant.

### TIER-02: Chia theo số lượng

Đây là phương pháp mặc định.

1. Sắp xếp entrant theo:
   - RatingSnapshot giảm dần.
   - RatedMatchCountSnapshot giảm dần.
   - Tổng trận thắng lịch sử giảm dần.
   - Athlete ID tăng dần.
2. Với `N` người và `T` tier:
   - `BaseSize = floor(N / T)`.
   - `Remainder = N mod T`.
   - Các tier từ 1 đến `Remainder` có `BaseSize + 1` người.
   - Các tier còn lại có `BaseSize` người.
3. Gán từ danh sách mạnh nhất vào Tier 1 rồi lần lượt đến Tier T.

Nếu số người nhỏ hơn số tier, không cho khóa setup và yêu cầu giảm số tier.

### TIER-03: Chia theo ngưỡng

Cho phép cấu hình một ngưỡng rating tối thiểu cho từng tier. Ví dụ:

```text
Tier 1: >= 1250
Tier 2: >= 1100
Tier 3: >= 950
Tier 4: < 950
```

Ràng buộc:

- Các ngưỡng phải giảm dần.
- Mọi rating phải rơi vào đúng một tier.
- Tier cuối không cần ngưỡng dưới.

### TIER-04: Điều chỉnh thủ công

- Cho phép đổi tier trước khi `SetupLocked`.
- Bắt buộc nhập lý do.
- Lưu Tier đề xuất và Tier cuối cùng riêng biệt.
- Không thay Global Rating khi đổi tier.
- Sau `SetupLocked`, chỉ cho mở khóa setup bằng thao tác đặc biệt có xác nhận và audit.

---

## 13. Chấp rack theo tier

### HANDI-01: Ma trận chấp

Mỗi giải có một ma trận chấp mặc định. Với mọi cặp tier khác nhau, lưu:

- Tier mạnh hơn.
- Tier yếu hơn.
- Số rack được cộng cho tier yếu hơn.

Quy tắc:

- Cùng tier mặc định chấp 0.
- Tier mạnh hơn không bao giờ được nhận điểm chấp.
- Số rack chấp là số nguyên từ 0 đến `Race - 1`.
- Mỗi cặp tier chỉ có một quy tắc.
- Ma trận phải đầy đủ trước khi khóa setup. Nếu thiếu cặp, hệ thống tự hiểu là 0 nhưng phải hiển thị rõ để tài khoản vận hành xác nhận.

Ví dụ mặc định cho bốn tier:

| Cặp | Người được chấp | Rack chấp |
|---|---|---:|
| T1 – T2 | T2 | 1 |
| T1 – T3 | T3 | 2 |
| T1 – T4 | T4 | 3 |
| T2 – T3 | T3 | 1 |
| T2 – T4 | T4 | 2 |
| T3 – T4 | T4 | 1 |

### HANDI-02: Override theo stage

- Một stage có thể dùng ma trận mặc định của giải hoặc có ma trận riêng.
- Khi không có override, dùng ma trận giải.
- Cho phép một stage tắt toàn bộ chấp bằng `UseTournamentHandicapMatrix = false`.
- Khi race của stage thay đổi, phải kiểm tra lại tất cả mức chấp.

### HANDI-03: Chụp điểm chấp vào trận

Khi tạo trận:

1. Đọc tier đã khóa của hai entrant.
2. Đọc quy tắc chấp có hiệu lực của stage.
3. Ghi `Player1HandicapRacks` và `Player2HandicapRacks` trực tiếp vào Match.
4. Chỉ một trong hai giá trị được lớn hơn 0.

Match đồng thời chụp bất biến `RaceTo`, `WinByTwo`, `MaxRace`, `BreakRule` và `RulesSnapshotVersion`. `Player1Score`/`Player2Score` là tỷ số chính thức để hiển thị; `Player1ActualRacks`/`Player2ActualRacks` được tổng hợp từ các `MatchRack` chưa hoàn tác và là dữ liệu duy nhất dùng tính rating.

Ví dụ chạm 5, bên B được chấp 2, rack thực tế A–B là 4–3: tỷ số chính thức là 4–5 nhưng rating Singles chỉ dùng 4–3.

Sửa ma trận sau đó không tự đổi trận đã bắt đầu hoặc đã kết thúc. Với trận `Scheduled` chưa bắt đầu, hệ thống cung cấp thao tác “Áp dụng lại mức chấp” có xem trước và xác nhận.

---

## 14. Chia bảng và sinh lịch vòng tròn

### DRAW-01: Chia bảng cân bằng tier

Đầu vào:

- Danh sách entrant đã có tier.
- Số bảng.
- Seed ngẫu nhiên được tạo một lần và lưu lại.

Thuật toán:

1. Tách entrant thành các nhóm theo tier.
2. Trong từng tier, sắp theo RatingSnapshot giảm dần.
3. Nếu bật random trong tier, xáo trộn bằng seed đã lưu.
4. Phân phối vào các bảng theo kiểu rắn:
   - Lượt thuận: A, B, C, ...
   - Lượt ngược: ..., C, B, A.
5. Sau lần phân phối đầu, chạy tối đa 1.000 phép hoán đổi trong cùng tier để giảm độ lệch tổng RatingSnapshot giữa các bảng.
6. Chọn phương án có độ lệch chuẩn rating trung bình nhỏ nhất.
7. Hiển thị kết quả xem trước.

Yêu cầu:

- Số người giữa các bảng chênh nhau tối đa 1.
- Số người của cùng một tier giữa các bảng chênh nhau tối đa 1 khi toán học cho phép.
- Lưu seed, tổng rating và rating trung bình của từng bảng.
- Cho phép kéo/chọn đổi người thủ công trước khi khóa.

### DRAW-02: Sinh trận vòng tròn

Với một bảng có `n` người:

- Một lượt tạo `n × (n - 1) / 2` trận.
- Hai lượt tạo `n × (n - 1)` trận.
- Mỗi cặp gặp đúng số lần cấu hình.
- Dùng circle method để phân vòng.
- Nếu số người lẻ, thêm một BYE ảo và không tạo trận cho BYE.
- Không gán địa điểm hoặc bàn.
- `ScheduledAt` có thể để trống và được nhập sau.

### DRAW-03: Khóa chia bảng

Trước khi khóa phải kiểm tra:

- Mọi entrant có tier.
- Mọi entrant nằm trong đúng một bảng.
- Ma trận chấp hợp lệ.
- Race hợp lệ.
- Số người đi tiếp không lớn hơn số người trong bảng.

Sau khi khóa, sinh các trận. Muốn chia lại phải xóa toàn bộ trận chưa bắt đầu của stage, nhập lý do và audit.

---

## 15. Bracket loại trực tiếp

### BRACKET-01: Kích thước bracket

- Kích thước bracket là lũy thừa 2 nhỏ nhất lớn hơn hoặc bằng số người tham dự.
- Các vị trí dư là BYE.
- Người gặp BYE tự động đi tiếp khi bracket được khóa.

### BRACKET-02: Giải loại trực tiếp ngay từ đầu

- Xếp entrant theo seed.
- Seed mặc định dựa trên Tier tăng dần rồi RatingSnapshot giảm dần.
- Phân bố seed mạnh sang các nhánh đối diện theo chuẩn bracket.
- Các entrant còn lại có thể random bằng seed đã lưu.

### BRACKET-03: Từ vòng bảng sang loại trực tiếp

- Lấy đúng số người đi tiếp mỗi bảng.
- Hạng nhất các bảng là nhóm seed trên.
- Hạng nhì và các vị trí tiếp theo là các nhóm seed sau.
- Tránh hai người cùng bảng gặp lại ở vòng loại trực tiếp đầu tiên khi tồn tại phương án hợp lệ.
- Nếu không thể tránh hoàn toàn, chọn phương án có số cặp trùng bảng ít nhất.
- Chỉ được sinh bracket khi mọi thứ hạng cần thiết đã được xác định.

### BRACKET-04: Đi tiếp

- Chỉ kết quả `Confirmed` mới tự động đưa người thắng vào trận tiếp theo.
- Match sau lưu `SourceMatchAId` hoặc `SourceMatchBId` để truy vết.
- Nếu mở lại trận nguồn trong khi trận sau chưa bắt đầu, xóa người được truyền sang và cập nhật lại sau khi xác nhận.
- Nếu trận sau đã bắt đầu, chặn mở lại trận nguồn. Tài khoản vận hành phải hủy hoặc mở lại trận sau trước, có lý do và audit.

---

## 16. Lịch thi đấu

### SCHED-01: Dữ liệu lịch

Mỗi trận có thể lưu:

- Ngày giờ dự kiến.
- Thời lượng dự kiến lấy từ stage.
- Thứ tự hiển thị trong ngày.
- Ghi chú.

Không lưu bàn hoặc địa điểm.

### SCHED-02: Kiểm tra xung đột

- Nếu hai trận của cùng một vận động viên có thời gian dự kiến chồng nhau, hiển thị cảnh báo.
- Cảnh báo không chặn lưu vì thời gian chỉ mang tính dự kiến.
- Không kiểm tra xung đột bàn.
- Không có check-in, gọi trận hoặc trạng thái đến muộn.

### SCHED-03: Trạng thái rút gọn

```text
Scheduled → InProgress → AwaitingConfirmation → Confirmed → Completed

Ngoài ra có:

Walkover
Cancelled
```

---

## 17. Điều hành và ghi điểm trận đấu

### MATCH-01: Màn hình ghi điểm

Màn hình phải tối ưu cho điện thoại và hiển thị:

- Tên hai vận động viên.
- Tier.
- RatingSnapshot.
- Race.
- Điểm chấp ban đầu.
- Rack thực tế.
- Tổng tỷ số.
- Người phá rack tiếp theo nếu sử dụng.
- Trạng thái trận.
- Lịch sử rack.

Nút thao tác chính có chiều cao tối thiểu 48 px:

- A thắng rack.
- B thắng rack.
- Hoàn tác rack cuối.
- Tạm dừng.
- Tiếp tục.
- Kết thúc bất thường.
- Xác nhận kết quả.

### MATCH-02: Bắt đầu trận

Chỉ trận `Scheduled` được bắt đầu.

Khi bắt đầu:

- Kiểm tra đủ hai vận động viên.
- Kiểm tra Race hợp lệ.
- Kiểm tra Handicap nhỏ hơn Race.
- Ghi `StartedAtUtc`.
- Chuyển trạng thái `InProgress`.
- Không có bước check-in hoặc gọi trận.

### MATCH-03: Ghi rack

Khi chọn người thắng rack:

1. Tạo MatchRack với số thứ tự tiếp theo.
2. Tăng `ActualScore` tương ứng.
3. Tính `TotalScore = Handicap + ActualScore`.
4. Xác định người phá tiếp theo theo luật giải.
5. Tăng `Version` của Match.
6. Nếu một bên đạt Race, chuyển `AwaitingConfirmation`.

Không cho thêm rack nếu trận không ở trạng thái `InProgress`.

### MATCH-04: Hoàn tác

- Chỉ hoàn tác rack cuối cùng.
- Xóa mềm MatchRack cuối và giảm ActualScore.
- Nếu trận đang `AwaitingConfirmation`, đưa về `InProgress`.
- Lưu audit log.
- Không cho hoàn tác trực tiếp sau khi `Confirmed`; phải mở lại trận.

### MATCH-05: Xác nhận kết quả

Với kết quả bình thường:

- Một và chỉ một bên phải có TotalScore đạt Race.
- Người còn lại phải có TotalScore nhỏ hơn Race.
- WinnerId được xác định tự động.
- Ghi `ConfirmedAtUtc` và tài khoản xác nhận.
- Chuyển trạng thái `Confirmed`.
- Cập nhật bảng vòng bảng hoặc bracket.
- Tạo RatingTransaction nếu đủ điều kiện.

### MATCH-06: Kết quả bất thường

Các loại:

- `Walkover`.
- `Cancelled`.

Yêu cầu:

- Chọn người thắng nếu loại kết quả yêu cầu.
- Nhập lý do bắt buộc.
- Không tính Global Rating.
- Vẫn đưa người thắng vào vòng sau nếu trận không bị Cancelled.
- Không tự tạo rack giả để đủ Race.
- Tỷ số public hiển thị ký hiệu kết quả thay vì tỷ số giả.

### MATCH-07: Chống ghi đè đồng thời

- Match có trường `Version` số nguyên.
- Mọi lệnh thêm rack, hoàn tác, tạm dừng hoặc xác nhận phải gửi Version hiện tại.
- Câu lệnh update phải có điều kiện theo ID và Version.
- Nếu không có bản ghi được update, trả HTTP 409 và yêu cầu tải lại trận.
- Không được âm thầm ghi đè dữ liệu từ trình duyệt khác.

### MATCH-08: Sửa trận đã xác nhận

- Chỉ tài khoản đã đăng nhập thực hiện được.
- Bắt buộc nhập lý do.
- Kiểm tra ảnh hưởng đến bảng, bracket và rating.
- Chặn nếu trận downstream đã bắt đầu.
- Hoàn tác rating cũ.
- Mở trận về `InProgress` hoặc `AwaitingConfirmation`.
- Sau khi xác nhận lại, tính lại bảng và rating theo thứ tự lịch sử.

---

## 18. Xếp hạng vòng bảng

### GROUP-01: Chỉ số

Mỗi người trong bảng có:

- Trận đã chơi.
- Thắng.
- Thua.
- Rack thực tế thắng.
- Rack thực tế thua.
- Hiệu số rack thực tế.
- Điểm vòng bảng.

Điểm:

Được tính dựa theo cấu hình điểm số (Custom Pointing Rules) của từng giai đoạn (ví dụ: Thắng được 3 điểm, Hòa 1 điểm, Thua 0 điểm). Trận Cancelled không tính là trận đã chơi.

Điểm chấp không được tính vào rack thắng, rack thua hoặc hiệu số rack.

### GROUP-02: Thứ tự xếp hạng

1. Số trận thắng giảm dần.
2. Nếu đúng hai người bằng nhau: đối đầu trực tiếp.
3. Nếu từ ba người bằng nhau: số trận thắng trong mini-table giữa các người bằng nhau.
4. Hiệu số rack thực tế trong mini-table.
5. Hiệu số rack thực tế toàn bảng.
6. Tổng rack thực tế thắng toàn bảng.
7. Nếu vẫn bằng nhau, trạng thái là `TieUnresolved` và tài khoản vận hành phải nhập kết quả play-off hoặc bốc thăm thủ công.

Không sử dụng Global Rating làm tiêu chí phụ cuối cùng.

### GROUP-03: Giải quyết bằng nhau thủ công

- Chọn thứ tự cuối của các vận động viên đang bằng nhau.
- Chọn phương thức `Playoff` hoặc `Draw`.
- Nhập ghi chú bắt buộc.
- Lưu thứ tự, tài khoản thực hiện và audit log.
- Sau khi giải quyết mới cho sinh bracket.

---

## 19. Trang công khai

### PUBLIC-01: Trang chủ

- Giải đang mở đăng ký.
- Giải đang diễn ra.
- Các trận đang diễn ra.
- Kết quả gần nhất.
- Top 10 Global Rating.

### PUBLIC-02: Danh sách và chi tiết giải

- Thông tin giải.
- Nội dung Pool.
- Điều lệ.
- Các stage và Race.
- Danh sách người đã được duyệt.
- Tier sau khi được công bố.
- Ma trận chấp.
- Lịch.
- Bảng đấu.
- Bracket.
- Kết quả chung cuộc.

### PUBLIC-03: Trận đấu

- Tên hai vận động viên.
- Tier.
- Race.
- Điểm chấp.
- Rack thực tế.
- Tổng tỷ số.
- Trạng thái.
- Lịch sử rack nếu giải cho phép công khai.
- Poll dữ liệu mỗi 5 giây khi `InProgress` hoặc `Paused`.
- Dừng polling khi `Confirmed` hoặc `Cancelled`.

### PUBLIC-04: Bảng xếp hạng chung

- Thứ hạng.
- Tên.
- Global Rating.
- Số trận rating.
- Thắng/thua.
- Rack thắng/thua thực tế.
- Phong độ 5 trận gần nhất.
- Phân trang 50 người mỗi trang.
- Tìm kiếm theo tên có dấu hoặc không dấu.

### PUBLIC-05: Hồ sơ vận động viên

- Tên hiện tại.
- Global Rating.
- Thứ hạng.
- Thống kê tổng.
- Lịch sử giải.
- Lịch sử trận.
- Lịch sử rating.
- Không hiển thị audit log hoặc tên cũ.

---

## 20. Dashboard quản lý

Dashboard hiển thị:

- Số giải Draft.
- Số giải mở đăng ký.
- Số giải đang diễn ra.
- Số RegistrationRequest đang Pending.
- Các trận đang InProgress.
- Các trận AwaitingConfirmation.
- Các trận dự kiến hôm nay.
- 10 thay đổi gần nhất trong audit log.

Không hiển thị bàn, địa điểm, check-in hoặc người đang được gọi.

---

## 21. Báo cáo và xuất dữ liệu

### REPORT-01: CSV

Cho phép xuất:

- Danh sách toàn bộ vận động viên.
- Bảng xếp hạng chung.
- Danh sách đăng ký của giải.
- Danh sách tier.
- Kết quả chia bảng.
- Lịch thi đấu.
- Kết quả vòng bảng.
- Danh sách trận và tỷ số.
- Kết quả chung cuộc.
- Lịch sử giao dịch rating.

Yêu cầu file CSV:

- UTF-8 có BOM.
- Dấu phân cách là dấu phẩy.
- Escape đúng dấu phẩy, dấu nháy và xuống dòng.
- Tên file có tên báo cáo và thời gian xuất.

### REPORT-02: In và PDF

- Cung cấp trang in riêng cho bảng đấu, bracket, lịch, BXH và kết quả.
- CSS `@media print` loại bỏ menu và nút thao tác.
- Không sinh PDF phía server.
- Người dùng dùng chức năng Print/Save as PDF của trình duyệt.

---

## 22. Audit log

### AUDIT-01: Hành động phải ghi log

- Tạo, sửa, khóa tài khoản.
- Tạo, sửa, ẩn, gộp vận động viên.
- Tạo, sửa, đổi trạng thái giải.
- Duyệt hoặc từ chối đăng ký.
- Chốt danh sách.
- Chia và sửa tier.
- Sửa ma trận chấp.
- Chia bảng và sinh bracket.
- Thêm, hoàn tác và xác nhận rack/trận.
- Mở lại hoặc sửa kết quả.
- Điều chỉnh hoặc tính lại rating.
- Hủy trận hoặc giải.

### AUDIT-02: Dữ liệu log

- ID.
- User ID và tên tài khoản tại thời điểm thao tác.
- Loại đối tượng.
- ID đối tượng.
- Hành động.
- Dữ liệu trước dạng JSON.
- Dữ liệu sau dạng JSON.
- Lý do.
- Địa chỉ IP.
- User-Agent rút gọn.
- Thời gian UTC.

Không ghi mật khẩu, cookie hoặc secret.

### AUDIT-03: Tra cứu

- Lọc theo thời gian.
- Lọc theo tài khoản.
- Lọc theo loại đối tượng.
- Lọc theo ID đối tượng.
- Phân trang.
- Không cho sửa hoặc xóa audit log từ giao diện.

---

## 23. Mô hình dữ liệu chi tiết

Các entity tối thiểu:

| Entity | Khóa và quan hệ quan trọng |
|---|---|
| AppUser | ASP.NET Core Identity user, không roles |
| Athlete | Hồ sơ vận động viên |
| AthleteAlias | Nhiều alias thuộc một Athlete |
| RegistrationRequest | Yêu cầu tên-only thuộc một Tournament |
| Tournament | Giải đấu |
| TournamentStage | Nhiều stage thuộc Tournament |
| TournamentEntrant | Liên kết Tournament–Athlete, unique theo cặp |
| TierThreshold | Ngưỡng tier khi dùng threshold mode |
| TierHandicapRule | Ma trận chấp cấp giải hoặc stage |
| TournamentGroup | Bảng trong stage vòng tròn |
| GroupMember | Liên kết Group–TournamentEntrant |
| Match | Trận đấu |
| MatchRack | Các rack thực tế thuộc Match |
| GroupTieResolution | Quyết định thủ công khi vẫn bằng nhau |
| RatingTransaction | Giao dịch rating bất biến |
| AuditLog | Nhật ký bất biến |

### Index và ràng buộc bắt buộc

- Unique `Tournament.Slug`.
- Unique `(TournamentId, AthleteId)` trên TournamentEntrant.
- Unique `(StageId, StrongerTier, WeakerTier)` trên TierHandicapRule.
- Unique `(GroupId, TournamentEntrantId)` trên GroupMember.
- Unique `(MatchId, Sequence)` trên MatchRack; khi hoàn tác vẫn giữ sequence cũ và rack mới dùng sequence tiếp theo.
- Index `Athlete.NormalizedName`.
- Index `Athlete.SearchName`.
- Index `Athlete.GlobalRating` giảm dần.
- Index `Tournament.Status`.
- Index `Match.Status`.
- Index `Match.ScheduledAtUtc`.
- Index `RatingTransaction.AthleteId, CreatedAtUtc`.
- Index `AuditLog.CreatedAtUtc`.

Mọi quan hệ lịch sử dùng delete behavior `Restrict` hoặc soft delete; không cascade delete dữ liệu trận, rating hoặc audit.

---

## 24. Route và điều hướng

### Public routes

```text
/
/tournaments
/tournaments/{slug}
/tournaments/{slug}/register
/tournaments/{slug}/participants
/tournaments/{slug}/groups
/tournaments/{slug}/bracket
/tournaments/{slug}/schedule
/tournaments/{slug}/results
/matches/{id}
/rankings
/athletes/{id}
```

### Management routes

```text
/account/login
/account/change-password
/management
/management/accounts
/management/athletes
/management/athletes/{id}
/management/athletes/merge
/management/tournaments
/management/tournaments/create
/management/tournaments/{id}
/management/tournaments/{id}/registrations
/management/tournaments/{id}/stages
/management/tournaments/{id}/tiers
/management/tournaments/{id}/handicaps
/management/tournaments/{id}/groups
/management/tournaments/{id}/bracket
/management/tournaments/{id}/schedule
/management/matches/{id}/score
/management/rankings
/management/reports
/management/audit
```

### JSON endpoints tối thiểu

```text
GET  /api/public/matches/{id}/score
POST /api/management/matches/{id}/start
POST /api/management/matches/{id}/racks
DELETE /api/management/matches/{id}/racks/last
POST /api/management/matches/{id}/pause
POST /api/management/matches/{id}/resume
POST /api/management/matches/{id}/confirm
```

Các POST/DELETE endpoint management phải yêu cầu cookie đăng nhập, anti-forgery token và Match Version.

---

## 25. Yêu cầu giao diện

### 25.1. Chung

- Responsive từ màn hình rộng 360 px.
- Ngôn ngữ giao diện: tiếng Việt.
- Ngày hiển thị `dd/MM/yyyy`.
- Thời gian hiển thị `HH:mm dd/MM/yyyy`.
- Rating hiển thị số nguyên.
- Tier hiển thị `Tier 1`, `Tier 2`, ...
- Màu không được là phương tiện duy nhất truyền đạt trạng thái.
- Mọi thông báo lỗi phải nói rõ nguyên nhân và cách xử lý.
- Các thao tác phá hủy phải có hộp thoại xác nhận.

### 25.2. Ghi điểm trên điện thoại

- Tên người chơi và tỷ số nằm trong viewport đầu tiên.
- Nút cộng rack của mỗi bên có chiều cao tối thiểu 48 px.
- Sau khi bấm phải vô hiệu hóa nút đến khi server phản hồi.
- Không optimistic update tỷ số trước khi server xác nhận.
- Khi HTTP 409, hiển thị “Trận đã được cập nhật trên thiết bị khác” và tải dữ liệu mới.
- Không cho màn hình tự tắt bằng code; trình duyệt và thiết bị tự quản lý.

### 25.3. Bracket

- Desktop hiển thị các vòng theo cột và cho cuộn ngang.
- Mobile hiển thị chọn từng vòng, không ép toàn bộ bracket vào một màn hình.
- Không cần thư viện bracket đồ họa nặng; dùng HTML/CSS.

---

## 26. Yêu cầu phi chức năng

### NFR-01: Hiệu năng

- Trang public thông thường phản hồi dưới 1 giây ở mạng nội bộ khi database dưới 100.000 trận.
- Thao tác ghi rack phản hồi dưới 1 giây trong điều kiện bình thường.
- Danh sách dài phải phân trang phía server.
- Không truy vấn N+1.
- Cache bảng xếp hạng public 60 giây và xóa cache sau khi rating thay đổi.
- Cache danh sách giải public 30 giây.

### NFR-02: Tải dự kiến

Thiết kế cho:

- Tối đa 5.000 vận động viên.
- Tối đa 1.000 giải lịch sử.
- Tối đa 100.000 trận.
- Tối đa 100 người xem đồng thời.
- Tối đa 10 tài khoản ghi kết quả đồng thời.

### NFR-03: Tính toàn vẹn

- Mọi cập nhật kết quả, rating, bracket phải dùng transaction.
- Không cho một Athlete đấu với chính mình.
- Không cho một Athlete xuất hiện hai lần trong cùng giải.
- Không cho một trận có hai Winner.
- Không cho TotalScore âm.
- Không cho Handicap bằng hoặc lớn hơn Race.
- Không cho Confirm trận bình thường nếu không có bên đạt Race.

### NFR-04: Khả năng khôi phục

- Có backup tự động mỗi ngày.
- Giữ 14 bản ngày và 6 bản tháng.
- Phải có tài liệu phục hồi.
- Mỗi tháng kiểm thử khôi phục một lần trên bản sao test.

### NFR-05: Logging

- Log mức Information cho start/stop, đăng nhập, đổi trạng thái giải và lỗi nghiệp vụ quan trọng.
- Log Error kèm correlation ID.
- Không log password, cookie hoặc connection secret.
- File log xoay theo ngày.
- Giữ log ứng dụng 30 ngày.

### NFR-06: Khả năng chuyển database

- Hạn chế raw SQL.
- Không dùng SQLite schema hoặc sequence.
- Dùng UTC DateTime và double để tương thích.
- Nghiệp vụ không phụ thuộc trực tiếp API SQLite.
- Riêng cấu hình WAL và backup được đặt trong lớp hạ tầng.

---

## 27. Cấu hình SQLite

- Database đặt ngoài `wwwroot`.
- Bật `PRAGMA journal_mode=WAL`.
- Bật `PRAGMA foreign_keys=ON`.
- Đặt `busy_timeout=5000` ms.
- Mỗi request sử dụng DbContext scoped.
- Giao dịch ghi phải ngắn.
- Không thực hiện network call trong transaction.
- Không tự chạy nhiều migration đồng thời.
- Không dùng IIS Web Garden.

Do WAL tạo file `-wal` và `-shm`, không được sao chép riêng file `.db` khi Application Pool còn chạy nếu không dùng SQLite Backup API.

---

## 28. Triển khai IIS

### 28.1. Cấu trúc thư mục server

```text
D:\Apps\Billiards\
├── current\
├── releases\
├── data\
│   └── billiards.db
├── keys\
├── logs\
└── backups\
```

### 28.2. Application Pool

- Tên: `Billiards`.
- .NET CLR Version: `No Managed Code`.
- Managed pipeline: Integrated.
- Enable 32-Bit Applications: False.
- Maximum Worker Processes: 1.
- Start Mode: OnDemand.
- Idle Timeout: 20 phút.
- Identity: ApplicationPoolIdentity.

### 28.3. Quyền thư mục

`IIS AppPool\Billiards` có:

- Read & Execute trên `current`.
- Modify trên `data`.
- Modify trên `keys`.
- Modify trên `logs`.
- Không có Modify trên toàn bộ `D:\Apps\Billiards`.

### 28.4. IIS Site

- Bắt buộc HTTPS trên production.
- Redirect HTTP sang HTTPS.
- Application physical path trỏ đến `current`.
- Cài .NET 10 Hosting Bundle sau khi IIS đã được cài.
- Restart IIS sau khi cài Hosting Bundle.
- `ASPNETCORE_ENVIRONMENT=Production`.
- Tắt detailed errors trên production.

### 28.5. Data Protection

- Persist Data Protection keys tại `D:\Apps\Billiards\keys`.
- Bảo vệ thư mục bằng quyền NTFS cho Application Pool.
- Sao lưu keys cùng database.

---

## 29. Quy trình phát hành

1. Chạy toàn bộ test.
2. Publish Release framework-dependent cho `win-x64`.
3. Tạo thư mục release theo version.
4. Sao chép artifact vào release mới.
5. Dừng Application Pool.
6. Sao lưu database và keys.
7. Chạy migration bằng migration bundle hoặc công cụ deploy đi kèm.
8. Trỏ `current` đến release mới hoặc thay nội dung `current`.
9. Khởi động Application Pool.
10. Kiểm tra `/healthz`.
11. Kiểm tra đăng nhập.
12. Kiểm tra trang BXH public.
13. Tạo và xóa một dữ liệu smoke test nếu được phép.
14. Nếu lỗi, dừng pool, phục hồi database và release trước.

Không tự động migrate database trong request đầu tiên của ứng dụng production.

---

## 30. Sao lưu và phục hồi

### 30.1. Backup định kỳ

Windows Task Scheduler chạy mỗi đêm:

1. Dừng Application Pool `Billiards`.
2. Sao chép `billiards.db`.
3. Sao chép thư mục `keys`.
4. Ghi file manifest gồm thời gian, version ứng dụng và kích thước database.
5. Khởi động Application Pool.
6. Xóa các bản ngày cũ hơn 14 ngày, trừ bản được giữ theo tháng.

Thời gian dừng dự kiến ở quy mô nội bộ chỉ vài giây.

### 30.2. Phục hồi

1. Dừng Application Pool.
2. Sao lưu riêng dữ liệu hiện tại để có thể quay lại.
3. Khôi phục database và keys cùng một mốc backup.
4. Đảm bảo version mã nguồn tương thích schema.
5. Khởi động Application Pool.
6. Kiểm tra health, đăng nhập, giải gần nhất và một trận lịch sử.
7. Chạy SQLite integrity check.

---

## 31. Health check và giám sát

Endpoint `/healthz` trả:

- HTTP 200 nếu ứng dụng chạy và có thể thực hiện truy vấn `SELECT 1` trên SQLite.
- HTTP 503 nếu không truy cập được database.
- Không trả connection string, đường dẫn vật lý hoặc stack trace.

Theo dõi tối thiểu:

- Trạng thái IIS site và Application Pool.
- HTTP 5xx.
- Dung lượng ổ đĩa.
- Dung lượng database.
- Số lỗi SQLite busy/locked.
- Kích thước thư mục log.
- Kết quả backup gần nhất.

---

## 32. Kế hoạch phát triển

### Sprint 1 — Nền tảng và đăng nhập

- Tạo solution và CI build.
- Razor Pages, Bootstrap, layout.
- EF Core SQLite và migration.
- Identity không roles.
- Tài khoản bootstrap.
- Audit service cơ bản.
- Health check.

### Sprint 2 — Vận động viên và đăng ký

- Hồ sơ vận động viên.
- Chuẩn hóa và tìm trùng.
- Alias, ẩn và gộp.
- Form đăng ký public.
- Duyệt đăng ký.

### Sprint 3 — Giải, stage, tier và handicap

- CRUD giải.
- Luật Pool và stage.
- Chốt danh sách và snapshot.
- Chia tier.
- Ma trận chấp cấp giải và stage.

### Sprint 4 — Chia bảng và vòng tròn

- Thuật toán chia bảng.
- Điều chỉnh thủ công.
- Sinh lịch vòng tròn.
- Bảng xếp hạng và tie-break.

### Sprint 5 — Trận đấu và rating

- Màn hình ghi rack.
- Concurrency Version.
- Xác nhận và kết quả bất thường.
- RatingCalculator.
- RatingTransaction và tính lại lịch sử.

### Sprint 6 — Bracket và public

- Single elimination.
- Group-to-knockout.
- Auto progression.
- Trang public, polling tỷ số.
- Hồ sơ và bảng xếp hạng.

### Sprint 7 — Báo cáo, hardening và IIS

- CSV và trang in.
- Audit browser.
- Security review.
- Performance review.
- Backup/restore script.
- Publish và triển khai IIS.
- User acceptance test.

---

## 33. Kiểm thử bắt buộc

### 33.1. Unit test

Phải có test cho:

- Chuẩn hóa tên Unicode và khoảng trắng.
- Bỏ dấu tiếng Việt, gồm `đ` và `Đ`.
- Phát hiện trùng chính xác.
- Công thức Global Rating.
- Delta hai người bằng 0.
- Điểm chấp không vào rack rating.
- Chia tier khi N chia hết và không chia hết cho T.
- Chia tier khi nhiều người bằng rating.
- Validate ma trận chấp.
- Áp dụng override stage.
- Số trận vòng tròn.
- Circle method với số người chẵn và lẻ.
- Tổng người giữa các bảng chênh tối đa 1.
- Xếp hạng vòng bảng.
- Mini-table ba người.
- Kích thước bracket và BYE.
- Auto progression.
- Tính TotalScore.
- Dừng trận khi đạt Race.

### 33.2. Integration test

- Đăng ký public rồi duyệt thành Athlete mới.
- Đăng ký public trùng Athlete cũ.
- Chốt danh sách và snapshot rating.
- Sinh giải vòng bảng hoàn chỉnh.
- Ghi rack có handicap và xác nhận.
- Cập nhật bảng và rating trong một transaction.
- Hai client ghi cùng Version, một client nhận 409.
- Sửa trận lịch sử và tính lại rating.
- Sinh bracket từ kết quả bảng.
- Winner đi đúng trận tiếp theo.

### 33.3. End-to-end/UAT

Kịch bản nghiệm thu chuẩn:

1. Tạo bốn tài khoản vận hành và xác nhận mọi tài khoản có cùng quyền.
2. Tạo 16 vận động viên, trong đó có tên trùng và tên không dấu.
3. Tạo giải Pool 9 bi, bốn bảng, bốn tier.
4. Nhận đăng ký chỉ bằng tên.
5. Duyệt và chốt danh sách.
6. Chia mỗi bảng một người từ mỗi tier.
7. Cấu hình T1–T2 chấp 1, T1–T3 chấp 2, T1–T4 chấp 3.
8. Sinh trận vòng bảng chạm 5.
9. Ghi một trận T1–T3 bắt đầu 0–2 và kết thúc tổng 4–5.
10. Xác nhận rack thực tế và rating không tính hai rack chấp.
11. Hoàn thành vòng bảng, kiểm tra thứ hạng.
12. Sinh bracket tám người.
13. Hoàn thành bracket và công bố vô địch.
14. Kiểm tra BXH Global Rating.
15. Xuất CSV và in bracket.
16. Sao lưu, phục hồi trên môi trường test và xác nhận dữ liệu nguyên vẹn.

---

## 34. Tiêu chí hoàn thành sản phẩm

Sản phẩm chỉ được xem là hoàn thành phiên bản 1 khi:

- Toàn bộ yêu cầu có mã AUTH, ATH, REG, RANK, TOUR, STAGE, TIER, HANDI, DRAW, BRACKET, SCHED, MATCH, GROUP, PUBLIC, REPORT và AUDIT đã được triển khai.
- Toàn bộ test bắt buộc chạy thành công.
- Không còn lỗi mức Critical hoặc High.
- Không còn lỗi làm sai điểm, rating, tier, handicap, bảng hoặc bracket.
- Có migration tạo database mới từ rỗng.
- Có quy trình nâng cấp database hiện có.
- Có artifact publish IIS.
- Có script backup và hướng dẫn restore.
- HTTPS hoạt động trên production.
- `/healthz` hoạt động.
- Đã hoàn thành kịch bản UAT mục 33.3.
- Có tài liệu vận hành ngắn cho người sử dụng.

---

## 35. Tiêu chí chuyển từ SQLite sang SQL Server

Không chuyển database chỉ vì dữ liệu lịch sử tăng. Chỉ xem xét chuyển khi có một trong các điều kiện:

- Cần chạy nhiều worker process hoặc nhiều server.
- Thường xuyên xảy ra SQLite busy/locked dù transaction đã tối ưu.
- Có trên 10 luồng ghi liên tục đồng thời trong thời gian dài.
- Cần high availability hoặc replication.
- Cần BI/report nặng trực tiếp trên database production.

Việc chuyển database không thuộc phiên bản 1.

---

## 36. Tài liệu tham chiếu kỹ thuật

- .NET support policy: https://dotnet.microsoft.com/en-us/platform/support/policy
- ASP.NET Core on IIS: https://learn.microsoft.com/en-us/aspnet/core/tutorials/publish-to-iis?view=aspnetcore-10.0
- ASP.NET Core Hosting Bundle: https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/iis/hosting-bundle?view=aspnetcore-10.0
- ASP.NET Core Identity: https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-10.0
- EF Core SQLite limitations: https://learn.microsoft.com/en-us/ef/core/providers/sqlite/limitations
- SQLite WAL: https://www.sqlite.org/wal.html

---

## 37. Kết luận triển khai

Đội phát triển phải ưu tiên tính đúng đắn của dữ liệu giải đấu, rating và bracket hơn các hiệu ứng giao diện. Giải pháp phải giữ đúng mô hình một ứng dụng ASP.NET Core, một SQLite database và một IIS worker process. Không tự bổ sung microservice, SPA framework, role/permission, Redis, SQL Server hoặc các chức năng đã ghi ngoài phạm vi nếu chưa có thay đổi yêu cầu bằng văn bản.
