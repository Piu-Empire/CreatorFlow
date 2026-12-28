# Kế hoạch mở CreatorFlow Dev bằng một lệnh

Theo [yêu cầu đã duyệt](requirements.md). Điểm vào duy nhất cho thành viên là `.\scripts\Start-CreatorFlowDev.ps1` từ thư mục gốc. Giữ PowerShell 5.1, Npgsql và các lớp seed đã có. Không thêm package, sửa WinForms, thay đổi quyền hay tạo endpoint HTTP để khởi tạo dữ liệu.

## 1. Kiểm tra máy và chuẩn bị bản Debug

**File** — `scripts/Start-CreatorFlowDev.ps1`.

- Kiểm tra Windows, .NET 10 SDK, danh sách file SQL cần thiết và cổng API 5187 trước khi ghi dữ liệu. Chặn hai lần khởi tạo đồng thời. Build API và client vào `bin/LocalDev` với restore mặc định của dotnet build, kể cả trên bản clone chưa có assets.
- Tách nhánh chạy bình thường của launcher khỏi `-Verify`. Chế độ kiểm thử không được tự tạo database, seed hay hỏi thiết lập. Giữ cách gọi từ shortcut cũ khi cấu hình đã đủ.

**Kiểm chứng** — Máy mới restore và build được. Thiếu SDK, lỗi restore, thiếu file, chạy trùng hoặc cổng bận phải dừng trước khi khởi tạo và chỉ rõ cách xử lý.

## 2. Nhận cấu hình và xác định đúng đích

**File** — launcher, `src/CreatorFlow.Api/Program.cs`, thêm `Services/Demo/LocalDevSetupCommand.cs` và `Repositories/Demo/LocalDevSetupRepository.cs` trong API.

- Đọc cấu hình dev riêng theo tài khoản Windows hoặc tái sử dụng thông tin kết nối local hợp lệ từ User Secrets cũ. Khi thiếu, hỏi tên tài khoản PostgreSQL và nhập ẩn mật khẩu. Không yêu cầu mật khẩu quản trị nếu tài khoản hiện có đủ quyền. Không sửa User Secrets hoặc appsettings.
- Thêm lệnh nội bộ chỉ chạy ở Debug và Development, kết thúc trước khi mở HTTP. Truyền dữ liệu nhạy cảm qua stdin của tiến trình con. Chỉ trả mã trạng thái và thông báo đã lọc. Giữ nguyên lệnh seed thủ công vì `DevSeedCommand.ReadPassword` yêu cầu terminal tương tác.
- Service quyết định trạng thái và thao tác được phép. Repository dùng Npgsql với đích cố định 127.0.0.1:5432, schema public. Từ chối cấu hình ngoài local, nhiều host hoặc chuyển tiếp không xác minh được. Thử kết nối trực tiếp creatorflow_dev trước. Chỉ khi database chưa tồn tại mới dùng database bảo trì postgres để kiểm tra và tạo đúng creatorflow_dev. Kiểm tra địa chỉ, cổng và tên database thực tế trước khi ghi. Không chạy schema hoặc seed trên postgres.

**Kiểm chứng** — Kiểm tra chỉ đọc phân biệt được database chưa có, trống, đã seed đúng, schema chưa hoàn chỉnh và dữ liệu lạ. Sai mật khẩu, PostgreSQL tắt hoặc sai đích không dẫn đến tạo database hay in bí mật.

## 3. Khởi tạo có xác nhận và bảo toàn dữ liệu

**File** — launcher, hai file setup ở bước 2, `src/CreatorFlow.Api/Repositories/Demo/DevSeedRepository.cs`. Tái sử dụng `DevSeedService` trong `Services/Demo/DevSeedCommand.cs` và các file SQL gốc, không sửa schema chung.

| Trạng thái | Xử lý |
|---|---|
| Chưa có database hoặc database thực sự trống | Hiện host, cổng, database và danh sách thao tác. Chỉ tạo database nếu thiếu, áp dụng schema và seed sau khi người chạy xác nhận rõ ràng. |
| Schema đủ 01 và 04–11, chỉ có dữ liệu nền chuẩn | Xin xác nhận riêng cho việc seed nếu xác minh được chưa có dữ liệu nghiệp vụ. |
| Đã seed hợp lệ | Kiểm tra dấu seed và membership bằng logic hiện có. Không seed lại, không ghi vào dữ liệu cũ. Nếu bản cũ hợp lệ theo launcher trước nhưng thiếu riêng bảng của 11, cảnh báo giới hạn cài đặt nền tảng và giữ luồng đăng nhập cũ. |
| Dữ liệu lạ, membership sai, schema dở dang hoặc trạng thái không chắc chắn | Dừng, nêu bước cần kiểm tra. Không tự nâng cấp, xóa hoặc tạo lại. |

- Hủy hoặc bỏ trống xác nhận thì không ghi. Sau xác nhận, kiểm tra lại trạng thái dưới khóa chống chạy đồng thời. Nếu trạng thái khác lúc hỏi, dừng. Dùng câu lệnh tạo database với tên cố định ngoài transaction. Chỉ đọc SQL từ danh sách cố định trong repo theo thứ tự 01, 04, 05, 06, 07, 08, 09, 10, 11. Bỏ 02, 03. Tôn trọng transaction của từng script, dừng ở lỗi đầu tiên và báo bước đã hoàn thành. Không cam kết rollback toàn bộ quá trình tạo database.
- Dùng mật khẩu mẫu ngẫu nhiên đáp ứng PasswordPolicy, chuyển qua callback của DevSeedService. Script 11 chỉ gán nền tảng cho project đã tồn tại. Khi tạo project mẫu mới trên schema có bảng project_platforms, gán các nền tảng đang hoạt động trong cùng transaction seed. Giữ tương thích seed thủ công trên schema cũ. Không cập nhật project đã seed.

**Kiểm chứng** — Hủy trước khi ghi giữ nguyên hiện trạng. Database mới có một project mẫu, ba membership đúng vai trò, 35 nội dung, 25 ý tưởng và đủ nền tảng. Lỗi giữa các script không dẫn đến chạy đè khi mở lại. Lỗi trong seed rollback cả dữ liệu mẫu và dấu seed.

## 4. Lưu thông tin theo người dùng và mở phiên Dev

**File** — launcher, các lớp setup ở bước 2. Đối chiếu `Services/Demo/LocalDevHost.cs` và `Forms/LoginForm.LocalDev.cs`.

- Dùng CLIXML mã hóa theo tài khoản Windows ngoài repo trong thư mục LocalAppData của CreatorFlow. Giữ tên `creatorflow_dev.clixml` cho tài khoản mẫu, dùng file riêng cho thông tin PostgreSQL mới. Không ghi đè file có sẵn. Lưu tạm mật khẩu mẫu đã mã hóa trước khi seed, chỉ chuyển thành cấu hình chính thức khi xác minh thành công. Nếu gián đoạn, kiểm tra lại trạng thái và thông tin tạm trước khi dùng, không tự đặt lại mật khẩu.
- Khi đã seed nhưng thiếu file, cho nhập ẩn mật khẩu mẫu hiện tại. Xác minh khớp tài khoản mẫu trước khi lưu bằng cơ chế kiểm tra mật khẩu hiện có. Sai hoặc hủy thì dừng, không sửa tài khoản. Không đưa bí mật vào tham số, log hoặc file trong repo.
- Cung cấp issuer và audience riêng cho phiên Dev khi thiếu, giữ khóa JWT ngẫu nhiên theo phiên của LocalDevHost. Giữ HTTPS loopback, xác minh chứng chỉ bằng mã ghim, cơ chế READY, đăng nhập qua API và đóng API khi thoát client. Dọn tiến trình do launcher tạo nếu khởi động lỗi.

**Kiểm chứng** — Cả máy mới và máy đã cấu hình đều hiện DEV LOCAL. Đăng nhập lần lượt Owner, Manager, Creator, chọn dự án, đăng xuất đổi vai trò. Đóng và mở lại không hỏi thiết lập, dữ liệu vẫn còn. Kiểm tra sai mật khẩu, thiếu file, API lỗi và không lộ bí mật.

## 5. Kiểm thử và hướng dẫn nhóm

**File** — `tests/CreatorFlow.Api.Tests/Demo/`, `tests/CreatorFlow.Api.Tests/Database/DevSeedDatabaseTests.cs`, `README.md`, `docs/DATABASE_SETUP.md`. Tận dụng nhóm LocalDevSession trong `tests/CreatorFlow.IntegrationTests/ApiClients/ProjectShellTests.cs`.

- Viết test cho giới hạn môi trường, quyết định theo trạng thái database, xác nhận, seed một lần và liên kết nền tảng. Hướng dẫn một lệnh, phần mềm cần có, quyền lần đầu, cách nhận biết đích, hủy, chạy lại, xử lý lỗi và giới hạn schema cũ.
- Kiểm tra tĩnh diff, đường truyền bí mật, nhánh Debug và danh sách SQL. Sau khi triển khai, trình phạm vi chạy theo post-change-test-workflow và chờ duyệt trước khi build, chạy test, mở app hay truy cập database.
- Khi được duyệt, build Debug và Release, chạy test liên quan. Thử lần đầu và các tình huống lỗi trên môi trường Windows/PostgreSQL local cô lập được xác nhận, không dùng database đang làm việc để giả lập máy mới. Kiểm tra mở lại, tương thích launcher cũ, chạy thường, demo và Release. Không xóa dữ liệu hoặc đóng phiên Dev đang dùng để lấy cổng.

**Kiểm chứng** — Đối chiếu bốn tiêu chí trong requirements, ghi riêng kết quả đạt, lỗi và phần chưa chạy. Nếu có lỗi, chỉ ghi nhận trong giai đoạn test và chuyển sang quy trình điều tra trước khi sửa.
