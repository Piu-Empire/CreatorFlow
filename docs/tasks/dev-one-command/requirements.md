# Đăng nhập nhanh cho nhóm bằng một lệnh

## Mục tiêu

Sau khi pull code, thành viên chạy `.\scripts\Start-CreatorFlowDev.ps1` từ thư mục gốc trong PowerShell để mở CreatorFlow với ba nút Owner, Manager và Creator. Dùng cùng lệnh cho lần đầu và các lần sau.

## Giả định cần duyệt

- Máy Windows đã cài .NET 10 SDK và PostgreSQL đang chạy tại 127.0.0.1 cổng 5432. Lần đầu có thể cần mạng để restore và tài khoản PostgreSQL có quyền tạo database.
- Một lệnh có thể hỏi thông tin PostgreSQL còn thiếu qua lời nhắc bảo mật và yêu cầu xác nhận trước khi ghi database. Thành viên không phải sửa file, chạy SQL hay nhập lệnh phụ.

## Phạm vi

- Kiểm tra điều kiện chạy, restore khi cần và chuẩn bị cấu hình riêng cho dev local, gồm kết nối, JWT và mật khẩu mẫu. Tự tạo bí mật còn thiếu cho môi trường mới. Không đưa bí mật vào Git, đối số, lịch sử lệnh hay log. Bảo vệ thông tin đăng nhập theo tài khoản Windows.
- Chỉ chuẩn bị database riêng creatorflow_dev trên máy hiện tại. Hiển thị đích và các thao tác để người chạy xác nhận trước khi tạo database, áp dụng schema hoặc seed. Hủy thì không ghi. Với database mới, dùng schema và dữ liệu mẫu tương thích với backend hiện tại, đối chiếu cả 11_project_platforms.sql vì hướng dẫn cũ chỉ tới 10.
- Tái sử dụng cấu hình và dữ liệu hợp lệ. Không ghi đè bí mật, tự đổi mật khẩu, xóa dữ liệu hay seed lại. Nếu đã seed nhưng thiếu thông tin đăng nhập, cho nhập ẩn mật khẩu mẫu hiện có. Nếu đích không an toàn, schema dở dang hoặc không xác định được trạng thái, dừng và hướng dẫn xử lý.
- Khởi chạy API Development và WinForms Debug qua cơ chế LocalDev hiện có. Cập nhật README và hướng dẫn database cho máy mới và máy đã thiết lập.
- Không cài phần mềm hệ thống, thay đổi database dùng chung, tự nâng cấp database có dữ liệu, bỏ qua xác thực hoặc thay đổi giao diện, quyền, Release, demo và cách chạy thường.

## Tiêu chí nghiệm thu

1. Trên máy đủ điều kiện chưa cấu hình, một lệnh và các xác nhận lần đầu đưa người dùng tới DEV LOCAL. Cả ba vai trò đăng nhập được, chọn dự án và đổi tài khoản sau khi đăng xuất.
2. Đóng và chạy lại cùng lệnh không yêu cầu thiết lập lại, không nhân đôi dữ liệu và giữ thay đổi đã lưu. Máy đã dùng launcher cũ tiếp tục hoạt động.
3. Thiếu công cụ, sai thông tin PostgreSQL, cổng bận, đích ngoài local, người dùng hủy hoặc lần khởi tạo bị gián đoạn đều có thông báo rõ, không lộ bí mật và không tự xóa dữ liệu để thử lại.
4. Chạy thường, demo và Release không bật đăng nhập nhanh. Hướng dẫn phân biệt rõ điều kiện cài sẵn và thao tác lần đầu.
