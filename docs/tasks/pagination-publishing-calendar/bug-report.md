# Lịch đăng và nội dung đã xuất bản

Điều tra tĩnh từ sáu ảnh và mã nguồn. Chưa chạy ứng dụng, truy vấn dữ liệu hay xác nhận log của phiên trong ảnh. Các đường dẫn dưới đây tính từ src.

## Thông báo khi sửa lịch

Ảnh 3 cho thấy CNT-001 đã xuất bản, chọn ngày 08/01/2027 rồi lưu chỉ nhận “Dữ liệu không hợp lệ”. CreatorFlow.Api/Services/ContentDetail/ContentDetailService.cs:80–81 trả content_locked (409) cho mọi chỉnh sửa nội dung đã xuất bản. CreatorFlow/Services/ContentService.cs:264–265 cũng chặn sửa. CreatorFlow/Controls/ContentDetailPanel.cs:978–998 gọi một trong hai đường lưu và đưa ContentValidationException qua CreatorFlow/Ui.cs:106, nơi mọi lỗi loại này đều thành InvalidInput. Chưa xác định đường lưu cụ thể trong ảnh.

Đề xuất phân biệt thay đổi ngày đăng khi bị khóa, ánh xạ sang thông báo Việt/Anh riêng. Giữ kiểm tra quyền và khóa tại Service. Tránh đổi chung mọi lỗi validation hoặc hiện thông báo lịch khi chỉ sửa tiêu đề.

## Đã xuất bản vẫn nằm trong Chưa xếp lịch

Ảnh 4–6 cho thấy CNT-002 đã xuất bản, ô ngày đăng chưa tích và thẻ vẫn xuất hiện dưới lịch. CreatorFlow.Api/Repositories/Workflow/WorkflowRepository.cs:64–65 chỉ cập nhật trạng thái và thời điểm sửa, nên ngày đăng có thể vẫn trống. CreatorFlow/Controls/CalendarDateLogic.cs:96–97 yêu cầu cả deadline lẫn PlannedPublishAt trống, không xét trạng thái. Vì vậy bài đang làm có hạn nhưng thiếu lịch bị bỏ sót, còn bài đã đăng thiếu cả hai ngày lại lọt vào.

Ảnh chi tiết hiển thị hạn 01/01/2027. CreatorFlow/Controls/ContentDetailPanel.cs:768 gán ô hạn bằng ngày hiện tại cộng 7 ngày khi card.Deadline trống, đúng với ngày chụp 25/12/2026. Dòng 970 giữ hạn gốc khi chưa sửa. Vì vậy giá trị nhìn thấy trên form chưa chứng minh dữ liệu có hạn. Khi được duyệt test, đối chiếu cùng ID sau tải lại. Thay đổi cách hiển thị ô hạn nằm ngoài phạm vi này.

Đề xuất tách hai nhóm theo requirements, lọc trạng thái cả với bài cũ. Xác nhận trước khi xuất bản thiếu ngày, lưu nguyên tử và kiểm tra lại trạng thái để tránh ghi đè lịch vừa được người khác đặt. CreatorFlow.Api/Services/ContentDetail/ContentDetailService.cs:457–458 chặn lịch nhập trước hạn. Cần duyệt ngoại lệ đăng sớm, tránh thay đổi quy tắc nhập thường hoặc lệch ngày do múi giờ.

CreatorFlow.Api/Repositories/Notifications/NotificationRepository.cs:34–45 đã loại PUBLISHED và ARCHIVED khỏi truy vấn nhắc hạn phân công. Chưa có bằng chứng nhắc đăng riêng đã phát sinh. Cần kiểm tra sau chuyển trạng thái và giữ lịch sử thông báo.

## Phân trang và cuộn

Ảnh 1–2 là yêu cầu bổ sung. CreatorFlow/Controls/ContentLibrary/ContentLibraryControl.cs:1580–1599 dựng hết các hàng sau lọc. CreatorFlow/Controls/IdeaBank/IdeaBankControl.cs:213–219 truyền toàn bộ danh sách vào bảng. Cần giữ đúng ID được chọn khi chia trang và khi mở từ tìm kiếm.

CreatorFlow/Controls/CalendarGridView.cs:108–109, 287–299 đã hỗ trợ bánh xe khi có hơn ba mục và chỉ vẽ tối đa ba thẻ. Ảnh 6 có đúng ba mục nên chưa chứng minh lỗi cuộn. Đề xuất thêm thanh kéo rõ ràng cho từng nhóm, tránh cuộn nhầm nhóm và che lưới trên màn hình nhỏ.

## Chênh lệch ngày giữa lịch và nhắc hạn, 27/12/2026

Lúc 02 giờ 12 tại Việt Nam ngày 27/12, UTC vẫn là 26/12. Lịch tính đến hết 29/12. Trên PostgreSQL local, tạo bài READY giao cho Owner trong dự án thử, hạn 29/12. Tải thông báo hai lần vẫn có 0 nhắc hạn. Lặp lại với hạn 28/12 thì nhận đúng 1 nhắc hạn. Bài đã xuất bản không có nhắc mới trong cả hai lượt.

CalendarControl.cs dòng 166 dùng DateTime.Today trên máy. NotificationService.cs dòng 34–36, 157–166 quy định ngày UTC, cộng 2 ngày thành 28/12. NotificationRepository.cs dòng 45 so ngày hạn với mốc này. Đây là khác biệt giữa hai quy ước hiện có, chưa có yêu cầu bắt buộc đồng bộ ngày nhắc theo múi giờ nào.

Đã sửa theo quyết định dùng giờ Việt Nam cho nhắc hạn. NotificationService lấy ngày UTC+7 cho ngưỡng hai ngày, phân loại trễ và khóa chống trùng. Không thay đổi ngày hạn lưu trong PostgreSQL. Lịch trên máy khách vẫn hiển thị theo ngày của máy. [Kiểm thử giao ngày](test-results.md) đã đạt trên PostgreSQL local.
