# REDESIGN-RISKS

Khi tiến hành dự án Redesign UX/UI cho hệ thống Billiards TTPM, chúng ta cần đối mặt và lên phương án giảm thiểu các rủi ro sau đây, do đặc thù kỹ thuật và nghiệp vụ của hệ thống hiện tại.

## 1. Rủi ro Phá vỡ Luồng Server-Side Rendering (SSR)
* **Vấn đề:** Ứng dụng hiện tại là ASP.NET Core Razor Pages, các thao tác thay đổi dữ liệu (Duyệt đăng ký, Xác nhận tỷ số, Cập nhật trạng thái) đều dùng `<form method="post">` ẩn và chuyển hướng trang (Post/Redirect/Get pattern).
* **Nguy cơ Redesign:** Nếu UX Designer đề xuất các luồng thao tác hoàn toàn In-page (dạng Single Page Application - click và cập nhật UI không tải lại trang), lập trình viên sẽ phải viết lại toàn bộ tầng logic thành các JSON REST APIs thay vì dùng Razor Page Handlers như hiện tại, dẫn đến phát sinh chi phí phát triển khổng lồ.
* **Khuyến nghị:** Redesign UI nên giữ nguyên cấu trúc điều hướng giữa các trang (Page-based). Nếu muốn "mượt", chỉ bổ sung AJAX ở một số tương tác nhỏ (như nút +/- điểm số).

## 2. Xung đột với SignalR (Live Score)
* **Vấn đề:** Màn hình `Bracket` và `Live Score` (ở public) hiện đang có mã JavaScript tĩnh (`site.js` hoặc tag `<script>`) lắng nghe ID của thẻ DOM cụ thể (như `id="match-123"`, `.p1-score`).
* **Nguy cơ Redesign:** Việc thay đổi cấu trúc cây HTML của các `Card` trận đấu, hoặc đổi tên các thẻ class, sẽ làm chết các đoạn Script cập nhật Real-time này mà hệ thống Build của .NET không cảnh báo lỗi.
* **Khuyến nghị:** Phải có một tài liệu "Data Attributes Contract" (Quy ước thuộc tính thẻ). Ví dụ: yêu cầu giữ nguyên thẻ `id="match-@match.Id"`, class `.p1-score`, `.p2-score`, `.match-status` khi thay đổi HTML layout.

## 3. Rủi ro về Hiển thị Bracket (Sơ đồ loại trực tiếp)
* **Vấn đề:** Bracket có kích thước ngang rất rộng khi số lượng người lớn (lũy thừa 2: 16, 32, 64 người). Giao diện hiện tại dùng `flex-row flex-nowrap overflow-auto`.
* **Nguy cơ Redesign:** Designer thường thiết kế Bracket trông rất đẹp trên Canvas rộng, nhưng trên Mobile hoặc màn hình dọc, UX có thể cực kỳ tồi tệ nếu không có giải pháp Zoom/Pan hoặc vuốt ngang thân thiện. 
* **Khuyến nghị:** Design cần đặc biệt chú ý đến không gian Mobile cho Bracket. Có thể cung cấp tính năng "Thu gọn/Mở rộng" Bracket.

## 4. Xung đột TempData (Hiển thị Lỗi / Thành công)
* **Vấn đề:** Các trạng thái Error/Success hiện đang phụ thuộc vào `TempData["SuccessMessage"]` và được render tĩnh thành `<div class="alert alert-success">` ở đầu trang.
* **Nguy cơ Redesign:** Nếu chuyển sang dùng Toast Notification dạng nổi (Overlay) bằng JS (Ví dụ: SweetAlert2), cần phải truyền giá trị TempData này từ Razor xuống thẻ `<script>`, dễ gây lỗi XSS nếu không encode kỹ, hoặc gặp lỗi mất Toast nếu user navigate quá nhanh.

## 5. Rủi ro Thay đổi Framework CSS (Bootstrap)
* **Vấn đề:** Mã nguồn HTML Razor phụ thuộc chặt chẽ vào các class Bootstrap (`col-md-6`, `d-flex`, `mb-3`...).
* **Nguy cơ Redesign:** Nếu Redesign yêu cầu chuyển sang TailwindCSS, toàn bộ các file `.cshtml` sẽ phải được viết lại HTML từ đầu. Đây là khối lượng công việc khổng lồ và rất dễ gây 버그 (bugs) giao diện.
* **Khuyến nghị:** UI mới NÊN tiếp tục kế thừa Bootstrap 5. Chỉ cần xây dựng lại file cấu hình biến SASS của Bootstrap (để sinh ra bảng màu/padding mới) hoặc đè biến CSS Custom Properties (như `site.css` đang làm). Tránh dùng Tailwind trừ khi đập đi xây lại toàn bộ view.

## 6. Trải nghiệm Trọng tài tại bàn đấu
* **Vấn đề:** Trọng tài thường dùng Mobile và phải thao tác nhanh chóng bằng 1 tay khi điểm vừa ghi.
* **Nguy cơ Redesign:** Nếu thu nhỏ các nút bấm (+1, -1, Walkover) hoặc thêm quá nhiều thao tác vuốt (swipe) sẽ gây khó khăn, thao tác nhầm hoặc giật lag. Đồng thời, nền tảng phải tránh các màu quá sáng gây chói mắt (và hao pin) tại không gian quán bida.
* **Khuyến nghị:** Giữ nguyên triết lý Typography siêu to (`display-1`), các khối cảm ứng (Touch Target) cực rộng và duy trì Dark Mode cho màn hình `Matches/Control`.
