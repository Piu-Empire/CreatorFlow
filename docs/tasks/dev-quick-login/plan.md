# Kế hoạch đăng nhập nhanh cho dev local

Theo [yêu cầu đã duyệt](requirements.md). Phạm vi là máy Windows đang dùng bộ seed creatorflow_dev. Giữ màn chọn dự án sau đăng nhập.

## 1. Lối khởi chạy riêng

- Thêm `scripts/Start-CreatorFlowDev.ps1` và hướng dẫn trong `docs/DATABASE_SETUP.md`. Chuẩn bị shortcut local ngoài repo sau khi được duyệt. Dùng cấu hình theo tiến trình, bản Debug, API Development chỉ nghe trên 127.0.0.1 và database creatorflow_dev tại PostgreSQL local. Không đổi User Secrets mặc định, không chạy schema hay seed.
- Kiểm tra cổng trước khi mở. Nếu đang bận, báo rõ và dừng, không nhận diện API chỉ bằng health check, không tắt tiến trình của người dùng. Chờ API do launcher mở sẵn sàng rồi mở WinForms. Dọn đúng tiến trình con khi kết thúc hoặc khởi động lỗi.
- **Xác minh** bằng lần chạy mới, cổng đã bận, database thiếu và API khởi động thất bại. Đảm bảo cấu hình dev không được truyền cho phiên chạy thường.

## 2. Cô lập thông tin đăng nhập và kết nối

- Trong launcher, đọc tệp CLIXML mã hóa theo tài khoản Windows hiện có ở LocalAppData. Dùng kênh cục bộ chỉ cho tiến trình con để cấp thông tin thử nghiệm cho WinForms. Không đưa mật khẩu vào dòng lệnh, log, biến môi trường, repo hay trường hiển thị. Chỉ truyền thông tin tối thiểu cho từng tiến trình.
- Trong `src/CreatorFlow.Api/Program.cs` và phần cấu hình Debug của launcher, kiểm tra Development, loopback, đích creatorflow_dev và dấu seed bằng kiểm tra chỉ đọc hiện có. Dùng chứng chỉ HTTPS tạm cho phiên trên loopback, ghim chứng chỉ của API vừa khởi chạy ở client dev. Khóa riêng chỉ cấp cho API, hủy dữ liệu tạm khi thoát. Không cài chứng chỉ tin cậy toàn máy.
- Trong `src/CreatorFlow/Program.cs` và `ApiClients`, chỉ bật khi Debug và do launcher khởi chạy. Giới hạn đúng origin, tắt proxy và chuyển hướng cho client này. Nếu xác minh thất bại, không gửi mật khẩu. Giữ nguyên xác thực và phân quyền server.
- **Xác minh** khi sai database, sai chứng chỉ, đổi tiến trình ở cùng cổng, chuyển hướng, thiếu tệp hoặc sai người dùng Windows. Kiểm tra log và tham số tiến trình không chứa mật khẩu. Không dùng dịch vụ ngoài hay thêm package.

## 3. Chọn tài khoản trên màn đăng nhập

- Trong `AuthenticationApplicationContext.cs`, `Forms/LoginForm.cs` và thành phần UI tách riêng chỉ biên dịch Debug, thêm nhóm DEV LOCAL gồm Owner, Manager, Creator theo style guide. Dùng tài nguyên Việt/Anh dành cho dev, giữ bố cục và thao tác đăng nhập tay.
- Chọn một vai trò gọi cùng luồng LoginAsync với email mẫu tương ứng. Khóa thao tác lặp trong lúc chờ, xử lý lỗi, chọn dự án và đăng xuất theo luồng hiện có. Không tự chọn dự án, lưu token lâu dài hoặc cấp quyền phía client. Sau đăng xuất vẫn chọn được tài khoản khác.
- **Xác minh** cả ba phiên nhận đúng tài khoản, vai trò và quyền dự án. Thử sai mật khẩu, ngắt API và đổi vai trò sau đăng xuất.

## 4. Kiểm thử và gỡ

- Thêm kiểm thử trong `tests/CreatorFlow.IntegrationTests` và `tests/CreatorFlow.Api.Tests` cho điều kiện bật, từ chối đích sai và bảo vệ thông tin đăng nhập. Theo post-change-test-workflow, trình phạm vi trước khi build và chạy. Kiểm tra Debug thường, Debug qua launcher, Release và --demo. Người dùng thao tác đăng nhập trên UI, đối chiếu API local và ghi kết quả trong thư mục task.
- Cập nhật `README.md` và `docs/DATABASE_SETUP.md` với cách chạy, tắt và danh sách tệp cần gỡ. Chạy bình thường phải tắt tính năng ngay. Khi được yêu cầu gỡ hẳn, bỏ shortcut, launcher và phần Debug riêng. Giữ database, tài khoản và tệp mật khẩu của người dùng.
- **Xác minh** Release không chứa chức năng nhanh, chạy thường không đọc tệp dev, --demo vẫn hoạt động offline và sau khi tắt vẫn đăng nhập thủ công được.
