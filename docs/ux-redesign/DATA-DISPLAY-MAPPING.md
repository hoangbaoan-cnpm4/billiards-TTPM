# DATA-DISPLAY-MAPPING

Tài liệu này ánh xạ (Mapping) giữa các trường dữ liệu Entity trong Database (`Domain/Entities`) và cách chúng được hiển thị trên giao diện (UI).

## 1. Giải đấu (Tournament)
| Trường DB (Entity) | Hiển thị trên UI (Tên Label/Data) | Ghi chú (Format) |
| :--- | :--- | :--- |
| `Name` | Tiêu đề trang (H1), Card Header | Chuỗi text. |
| `GameType` | Thể thức thi đấu (`Pool8`, `Pool9`, `Pool10`) | Dùng hàm `.GetDisplayName()` Enum (VD: "Pool 8 bi"). |
| `Status` | Trạng thái hiện tại | Hiển thị trong Badge xám/đen (Draft, Open, SetupLocked...). |
| `RegistrationOpenAtUtc` | Thời gian đăng ký (Bắt đầu) | Chuyển đổi sang `LocalTime()`, Format: `dd/MM/yyyy HH:mm`. |
| `ExpectedStartDate` | Dự kiến bắt đầu | Format: `dd/MM/yyyy`. Nếu Null: "Chưa rõ". |
| `MaxParticipants` | Giới hạn người tham gia | Nếu Null: "Không giới hạn". |
| `RulesContent` | Điều lệ & Quy định | Văn bản Markdown -> Render thành HTML thô (Markdig). |

## 2. Vận động viên (Athlete & Entrant)
| Trường DB (Entity) | Hiển thị trên UI (Tên Label/Data) | Ghi chú (Format) |
| :--- | :--- | :--- |
| `Athlete.DisplayName` | Tên VĐV | Hiển thị đậm (Bold) khi chiến thắng trận đấu. |
| `Athlete.GlobalRating`| Rating | Chữ số nguyên. Dùng để xếp thứ tự. |
| `Entrant.FinalTier` | Hạng (Tier) | Thường kẹp chung thẻ Badge Warning (Ví dụ: `Tier 2`). |
| `Leaderboard.Points` | Điểm xếp hạng bảng | Cột `Điểm` màu xanh Text-Info, size bự. |
| `Leaderboard.Difference`| Hiệu số ván thắng/thua | Cộng thêm dấu `+` đằng trước nếu dương (`> 0`). Màu Xanh/Đỏ tùy thuộc. |

## 3. Trận đấu (Match)
| Trường DB (Entity) | Hiển thị trên UI (Tên Label/Data) | Ghi chú (Format) |
| :--- | :--- | :--- |
| `Player1Score`, `Player2Score` | Tỷ số / Score | Formatted to thẻ Badge Pill Dark trong Sơ đồ, hoặc Display-1 bự ở màn Control. |
| `BracketNode` | Node nhánh đấu | VD: `R16-1`, `W-R1-2`. Hiển thị thành title nhỏ trên Match Card. |
| `WinnerId` | Kết quả chiến thắng | Dùng điều kiện Razor (`WinnerId == Player1Id`) để bôi đậm Text chữ màu Xanh (text-success) cho người thắng. |
| `Status` | Trạng thái (Match Status) | Badge nhỏ. Được map với JS (`getStatusText(status)`) trong Live SignalR. |

## 4. Quản lý Rủi ro Data Mapping (Thiếu sót)
* **Xử lý Null:** Nếu `Player1` hoặc `Player2` chưa được gán ID (do bốc thăm Bracket bị bye, hoặc đợi nhánh), UI fallback về chuỗi `(Trống / Bye)` hoặc `Chưa xác định`.
* **Cấu hình Race (Điểm chạm):** Không nằm ở Match mà nằm ở `TournamentStage.Race`. Màn hình Control phải lấy `Handicap` đè lên `Race` mặc định để tính. (Công thức: `Match.Player1Handicap ?? Stage.Race`). Do đó, phải hiển thị rõ cho trọng tài điểm đích của từng người.
