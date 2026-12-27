# Kiểm tra PostgreSQL local ngày 27/12/2026

Chạy trên creatorflow_dev qua API dev tại 127.0.0.1. Không chạy lại seed. Các ca ghi dùng dự án tạm và đã dọn sau khi chạy. Dự án demo vẫn có 35 nội dung và 25 ý tưởng.

- PublicationDatabase đạt 2/2. Ghi lịch sử lỗi thì trạng thái và ngày được hoàn tác. Hai yêu cầu đồng thời chỉ ghi một lần. Lịch đổi trong lúc chờ xác nhận được giữ lại.
- BoardDatabase, IdeaPersistenceTests và ContentPlanningPersistenceTests đạt 8/8. LocalDevSession đạt 3/3, gồm cấu hình client, ba vai trò dev và mở, đóng CNT-002 trong lịch ngày mà vẫn giữ ngày và từ khóa.
- API trả 35 và 25 ID riêng biệt, 5 ID cuối đều từ 5 đến 1. Tìm CNT-006 và tiêu đề ý tưởng cuối mỗi trường hợp trả đúng một mục. Tìm không khớp trả rỗng. Lọc trạng thái ra 6 nội dung đã đăng và 9 ý tưởng đúng nhóm. Đảo chiều sắp xếp tiêu đề nội dung cho thứ tự đảo ngược.
- Dùng ApiBoardBackend.ToCard và CalendarDateLogic trên dữ liệu API thật. Có 47 mốc, 17 chưa xếp lịch, 14 sắp đến hạn. ID và thứ tự khớp SQL. CNT-002 có hạn nhưng chưa có ngày đăng. CNT-034 nằm cả hai nhóm. CNT-006 và CNT-007 đã đăng không nằm trong nhóm nào, kể cả khi CNT-007 thiếu ngày. Lọc không khớp trả 0 ở cả hai nhóm.
- API từ chối xuất bản thiếu xác nhận với 409, không đổi READY, ngày và lịch sử. Xác nhận ghi ngày 27/12, giữ nguyên hạn 28 hoặc 29/12. Bài có lịch 01/01/2027 giữ nguyên ngày. Mỗi bài ghi đúng một lịch sử. Yêu cầu lặp bị chặn. Đổi và xóa ngày đều trả published_schedule_locked với đúng câu tiếng Việt. Giữ ngày và sửa thông tin khác trả content_locked.
- Bài đã đăng không sinh thêm nhắc hạn. Thông báo trước khi đăng vẫn còn. Xem [chênh lệch ngày](bug-report.md). Chưa xác định có cơ chế nhắc đăng riêng để kích hoạt độc lập.
- Bổ sung 11/11 ca offline về lọc lịch và phân trang Kho nội dung Việt/Anh. Chưa thao tác lại bằng tay trong phiên này do app ở màn hình đăng nhập. Kết quả thao tác trước đây nằm trong [lượt trước](../local-demo-mode/test-results.md).

## Kiểm tra tiếp trên phiên Owner và sửa nhắc hạn

- Kho nội dung trang 4 hiển thị 31–35, mở đúng CNT-005. Ngân hàng ý tưởng trang 3 hiển thị 21–25, cuộn xuống cuối mở đúng IDEA-001. Nút Tiếp bị khóa ở cả hai trang cuối.
- Lịch có 47 mốc, 17 bài chưa xếp lịch và 14 bài sắp đến hạn. Cuộn chuột và kéo thanh cuộn đến CNT-034, kéo riêng nhóm hạn đến CNT-030. Mở CNT-034, thấy câu hỏi xác nhận, chọn Chưa vẫn Sẵn sàng. Đóng chi tiết vẫn ở lịch.
- Build CreatorFlow.Api.Tests và phụ thuộc thành công, 1 cảnh báo CS8524 có sẵn trong FakeNotificationRepository. Nhóm Notifications đạt 15/15. PublicationDatabase đạt 3/3 với bản mới và PostgreSQL local.
- Bài kiểm tra dùng đồng hồ giả lập với NotificationService và NotificationRepository thật. Hạn 29/12 bắt đầu được nhắc lúc 00 giờ ngày 27/12 theo UTC+7. Lúc 07 giờ không nhắc trùng. Đến cuối 29/12 vẫn là nhắc gần hạn, sang 30/12 thành quá hạn. Không khởi động lại phiên Owner đang mở.
