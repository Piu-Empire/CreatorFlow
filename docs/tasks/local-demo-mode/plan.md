# Kế hoạch đăng nhập dev local và --demo

[Yêu cầu đã duyệt](requirements.md) · Kế hoạch đã được duyệt. Phần chạy thử offline và phần ghi PostgreSQL được xác nhận riêng.

| Luồng | Điểm vào | Dữ liệu và danh tính |
|---|---|---|
| Demo offline | `dotnet run --project src/CreatorFlow -- --demo` | Mở Bảng sản xuất với Demo Owner trong RAM. Đóng ứng dụng để đặt lại. |
| Dev local | API Development tại `http://localhost:5080`, WinForms dùng `Api__BaseUrl` trong phiên chạy riêng | Đăng nhập bằng email và mật khẩu, chọn Project theo UX hiện có. PostgreSQL lưu thay đổi. |
| Mặc định | Mở ứng dụng như hiện tại | Giữ cấu hình, xác thực và chọn Project hiện hành. Không tự chuyển sang demo khi có lỗi. |

## 1. Chuẩn bị bộ dữ liệu cho hai chế độ

- Đặt mô tả dữ liệu mẫu trong nguồn C# dùng chung cho hai đường tạo dữ liệu, không đưa logic seed vào Form hoặc hợp đồng HTTP. Dùng khóa mẫu ổn định để liên kết bản ghi, ánh xạ sang ID thực khi lưu. Mốc ngày tính từ ngày khởi tạo.
- Một CreatorFlow Demo Project, ba thành viên Owner, Manager, Creator. Tạo tổng cộng 35 nội dung và 25 ý tưởng trong Project, gồm đủ bảy giai đoạn, nền tảng qua ContentPlatforms, phân công Creator, lịch sử hợp lệ và Review chờ duyệt. Owner của Project phải có membership OWNER. Không cấp System Admin.
- Có bài READY thiếu lịch với hạn tương lai, READY có lịch, PUBLISHED có và thiếu lịch. Bao gồm hạn trống, hôm qua, hôm nay, +1, +2 và +3 ngày. Mỗi nhóm dưới lịch có hơn ba thẻ và có bài thuộc cả hai nhóm.
- **Kiểm chứng** bằng kiểm thử không cần database với ngày cố định, gồm thời điểm giao năm. Đếm theo Project, kiểm tra khóa liên kết, quyền, số lượng và thứ tự hai nhóm lịch.

## 2. Khởi động --demo độc lập

- Trong `src/CreatorFlow/Program.cs`, xử lý cờ sau khi khởi tạo WinForms và ngôn ngữ, trước khi đọc cấu hình API hoặc tạo dịch vụ mạng. Giữ nguyên `--test` và luồng thường.
- Dùng constructor nhận Service của `Forms/Board/BoardForm.cs` và các repository trong `Repositories/InMemory`. Khởi tạo CurrentSession cho thành viên Owner thuộc Project mẫu. Chỉ nạp bộ dữ liệu mới khi có cờ, tránh cộng dồn vào seed có sẵn hoặc đổi mặc định của test khác. Các màn hình trong phiên dùng chung dữ liệu và ID.
- Tận dụng luồng Board, Kho nội dung, Ngân hàng ý tưởng, Lịch và Chi tiết hiện có. Hiển thị rõ tên Project demo. Dùng trạng thái không khả dụng hiện có cho tính năng cần máy chủ. Không khởi tạo JWT, AI trực tuyến, SMTP hoặc kết nối database.
- **Kiểm chứng** mở demo với cấu hình API không hợp lệ trong riêng tiến trình thử. Kiểm tra chuyển màn hình, quyền Owner, đồng bộ dữ liệu sau thao tác, đóng và mở lại. Chạy thường vẫn hiện đăng nhập.

## 3. Tạo lệnh seed riêng cho API Development

- Dự kiến dùng `dotnet run --project src/CreatorFlow.Api -- --seed-dev` với profile Development. Tách nhánh lệnh trong `src/CreatorFlow.Api/Program.cs` trước khi khởi động máy chủ. Không thêm endpoint seed hoặc tự chạy seed khi mở app.
- Đọc cấu hình qua `Data/DatabaseConfiguration.cs`. Chỉ cho phép Development, PostgreSQL loopback và tên database dev đã xác nhận. Đề xuất `creatorflow_dev`. Từ chối đích không rõ, nhiều host hoặc ngoài máy. Không in chuỗi kết nối. Kiểm tra schema, cột và danh mục cần thiết trước khi ghi. Thiếu thành phần thì báo cụ thể và dừng, không tự áp dụng SQL hay migration.
- Tạo ba tài khoản `owner@creatorflow.dev`, `manager@creatorflow.dev`, `creator@creatorflow.dev` ở trạng thái hoạt động và đã xác minh chỉ trong database dev. Nhận mật khẩu qua nhập ẩn lúc khởi tạo, áp dụng quy tắc mật khẩu hiện hành, tạo hash BCrypt riêng từng tài khoản. Không lưu mật khẩu rõ trong mã, log, tham số dòng lệnh hay tài liệu.
- Giữ nguyên `AuthService.LoginAsync`, `AuthRules.VerifyPassword`, kiểm tra JWT và quyền tại Service. Không dùng giá trị DEV_HASH trong `database/02_seed.sql` làm thông tin đăng nhập.
- **Kiểm chứng** kiểm thử cấu hình giả cho môi trường sai, host từ xa, tên database sai và mật khẩu không hợp lệ. Bảo đảm lệnh không mở API hoặc ghi dữ liệu trong các trường hợp này.

## 4. Ghi PostgreSQL an toàn và xử lý chạy lặp

- Tách quy tắc khởi tạo ở Service và truy cập dữ liệu qua repository interface cùng implementation Npgsql trong `src/CreatorFlow.Api`. Đối chiếu `database/01_schema.sql`, các cập nhật 04–10 và tài liệu setup. Giữ nguyên script seed cũ. Không thêm package hay bảng mới.
- Trong một transaction, khóa theo bộ seed để tránh hai lần chạy đồng thời. Chỉ khởi tạo trên database dev riêng đã xác nhận, không có dữ liệu nghiệp vụ xung đột. Tạo hoặc dùng lại danh mục chuẩn theo mã, lấy ID thật khi chèn. Ghi người dùng, Project, membership, ý tưởng, nội dung, liên kết, phân công, lịch sử và Review theo thứ tự khóa ngoại. Dùng SQL tham số hóa.
- Nếu đã nhận diện đủ Project và ba tài khoản mẫu với đúng quan hệ, báo đã khởi tạo và bỏ qua toàn bộ lần ghi. Không đặt lại mật khẩu, ngày, trạng thái hay nội dung đã chỉnh. Nếu trùng email, seed cũ, dữ liệu dở dang hoặc không rõ nguồn gốc thì dừng và báo xung đột. Lỗi ghi phải rollback. Không xóa hoặc tự sửa dữ liệu có sẵn.
- **Kiểm chứng sau khi được phép** chạy lần đầu, lần hai sau chỉnh sửa, thử xung đột và lỗi giữa transaction trên database thử nghiệm. Đối chiếu số lượng, quan hệ, dữ liệu giữ nguyên và không có bản ghi dở dang.

## 5. Hướng dẫn chạy và kiểm thử nghiệm thu

- Cập nhật `README.md` và phần liên quan trong `docs/DATABASE_SETUP.md` với cách chạy offline, cấu hình local theo tiến trình, các điều kiện schema, tạo tài khoản, seed lại và xử lý xung đột. Không thay cấu hình Render, không ghi bí mật. Nêu rõ không chạy `02_seed.sql` chồng lên bộ seed dev.
- Thêm kiểm thử liên quan trong `tests/CreatorFlow.IntegrationTests` và `tests/CreatorFlow.Api.Tests`. Tách ca cần PostgreSQL khỏi nhóm offline. Kiểm tra tĩnh phạm vi thay đổi, luồng khởi động, tài nguyên Việt/Anh và bí mật.
- **Đợt offline** theo post-change-test-workflow, trình phạm vi trước khi build và chạy test. Mở app thật với --demo, kiểm tra 4 trang nội dung và 3 trang ý tưởng, mỗi trang cuối có 5 mục. Thử lọc, mở đúng ID, hai thanh cuộn, lịch tháng/tuần/ngày, cửa sổ hẹp, hủy và xác nhận xuất bản, đăng sớm, khóa đổi lịch và reset khi mở lại.
- **Đợt dev local** xác nhận host, cổng, database và quyền ghi trước khi seed hoặc chạy kiểm thử có tác động. Chỉ dùng API local, kiểm tra đăng nhập đúng/sai, chọn Project, phân quyền ở UI và Service, đăng xuất, mở lại và dữ liệu còn lưu. Người dùng tự thao tác đăng nhập trên giao diện theo quy định computer-use. Có thể kiểm tra API bằng tài khoản thử nghiệm trong phạm vi đã duyệt.
- Ghi kết quả thực tế từng đợt, phân biệt phần chưa kiểm chứng. Trong lúc test chỉ quan sát. Nếu có lỗi, hoàn tất các ca độc lập và lập báo cáo trước khi sửa.
