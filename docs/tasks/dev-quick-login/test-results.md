# Kết quả kiểm tra đăng nhập nhanh

- Build CreatorFlow.slnx Debug và Release vào bin/LocalDev đều thành công với 0 lỗi, 7 cảnh báo mỗi bản. Kiểm tra nhị phân Release không thấy LoginLocalAsync hay LocalDevHost. Mở Release với --demo và URL API không hợp lệ vẫn vào Bảng sản xuất có CNT-006.
- 9 test API và 16 test tích hợp offline liên quan đều qua, bao gồm điều kiện đích dev, lịch và trường hợp mở rồi đóng chi tiết với backend giả lập.
- Shortcut Desktop mở đúng bản Debug, nhóm DEV LOCAL có Owner, Manager, Creator. Phiên đăng nhập thường không có nhóm này. API mới chỉ nghe trên 127.0.0.1:5187. Khởi chạy thêm với -Verify bị chặn đúng khi cổng bận và giữ nguyên tiến trình API trước đó.
- Dùng client đã build và chứng chỉ của tiến trình API do shortcut tạo để kiểm tra độc lập. Ba tài khoản nhận đúng vai trò dự án 1, tải 35 thẻ, đọc CNT-002 và đăng xuất. Sai mật khẩu, sai chứng chỉ đều bị từ chối. Không seed hoặc cập nhật nội dung.
- Kiểm thử kết hợp qua -Verify chưa đạt. Xem [báo cáo lỗi](bug-report.md). Chưa xác minh trực tiếp việc bấm nút đăng nhập, giữ lịch khi đóng chi tiết sau đăng nhập thật, tình huống mất API giữa phiên, chuyển hướng HTTP hoặc dùng tài khoản Windows khác.

## Lượt kiểm tra sau sửa test ngày 27/12/2026

- Build CreatorFlow.IntegrationTests và các dự án phụ thuộc vào bin/CalendarCheck thành công, 0 lỗi, 6 cảnh báo. 14/14 test offline liên quan qua.
- Đã giữ nguyên phiên Owner đang mở. Chạy nhóm LocalDevSession trực tiếp với chứng chỉ của API local PID 28036 tại 127.0.0.1:5187. Hai ca về cấu hình client và đăng nhập ba vai trò qua. Ca lịch hết hạn khi dọn cửa sổ test, xem [báo cáo](bug-report.md).
- Trên WinForms thật, mở ngày 26/12 từ lịch tháng, mở CNT-002 từ Chưa xếp lịch, cuộn đến mốc thứ sáu và mở đúng CNT-006. Đóng xong vẫn ở lịch. Lọc CNT-002 rồi mở và đóng, ngày và từ khóa được giữ. Mở CNT-004 từ Sắp đến hạn cũng giữ lịch. Đã xóa từ khóa và trả lịch về 27/12. Không ghi thay đổi lên nội dung.

## Kiểm tra sau khi sửa vòng đời cửa sổ ngày 27/12/2026

- Build CreatorFlow.IntegrationTests và các dự án phụ thuộc vào bin/CalendarCheck thành công, 0 lỗi và 0 cảnh báo. Nhóm offline liên quan đạt 14/14.
- PostgreSQL creatorflow_dev qua API local đang chạy. Ca LocalDevSession_OwnerKeepsCalendarWhenOpeningDetail đạt khi chạy riêng (6 giây) và khi chạy cùng nhóm (2 giây). Chi tiết CNT-002 tải xong và đóng được, giữ nguyên lịch ngày, ngày đã chọn và từ khóa. Cửa sổ test đã giải phóng và luồng STA kết thúc.
- LocalDevSession đạt 3/3, bao gồm ca lịch trên, kiểm tra cấu hình client, đăng nhập và quyền dự án Owner, Manager, Creator, đăng xuất và từ chối thông tin đăng nhập hoặc chứng chỉ sai.
