# Đăng nhập nhanh tạm thời cho dev local

## Mục tiêu

Mở CreatorFlow trên máy dev, chọn Owner, Manager hoặc Creator bằng một lần bấm và dùng dữ liệu có sẵn của creatorflow_dev. Có thể tắt ngay và gỡ riêng sau khi test xong.

## Phạm vi và giả định cần duyệt

- Chuẩn bị sẵn lối khởi chạy riêng trên máy này cho API và WinForms Debug. Chỉ bật đăng nhập nhanh khi chủ động chạy lối này với API Development local, đúng database creatorflow_dev. Giữ cách chạy thông thường và --demo.
- Màn hình đăng nhập có ba nút cho ba tài khoản mẫu, có nhãn dev local. Một lần bấm gọi đăng nhập hiện có và mở màn chọn dự án theo UX. Đăng xuất để đổi vai trò. Giữ đăng nhập thủ công.
- Dùng thông tin thử nghiệm đã mã hóa theo người dùng Windows ở ngoài repo. Không lưu mật khẩu trong mã nguồn, đối số, log hoặc cấu hình dùng chung. Không gửi thông tin sang máy chủ khác, kể cả qua chuyển hướng. Nếu không xác minh được đúng API dev hoặc thiếu thông tin, dừng đăng nhập nhanh và giải thích cách khắc phục.
- Không tự seed lại, không thay đổi quyền, không tạo đường tắt bỏ qua xác thực, không tự chọn dự án. Bản Release không chứa chức năng đăng nhập nhanh.

## Tiêu chí nghiệm thu

1. Từ lối khởi chạy dev, mỗi vai trò đăng nhập được bằng một lần bấm, không cần nhập lại email hay mật khẩu. Kiểm tra vai trò thật khi vào dự án, đăng xuất và đổi tài khoản.
2. Thử thiếu thông tin, sai mật khẩu, API tắt, cổng bị chiếm và đích ngoài local. Không lộ bí mật hay sử dụng nhầm phiên.
3. Ra khỏi chế độ dev thì không còn nút nhanh. Có hướng dẫn tắt và gỡ, không làm mất dữ liệu PostgreSQL. Chạy thường, Release và --demo giữ nguyên hành vi.
