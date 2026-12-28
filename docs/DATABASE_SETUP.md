# Thiết lập PostgreSQL cho CreatorFlow

Tài liệu này dành cho thành viên mới clone/pull CreatorFlow về máy và cần kết nối ứng dụng với database local.

<a id="dev-local"></a>
## Đăng nhập dev local với dữ liệu mẫu

Để đăng nhập nhanh sau khi pull trên Windows, dùng [một lệnh cho nhóm](#quick-dev). Các bước chuẩn bị thủ công dưới đây dành cho người muốn tự chạy backend. Nếu chỉ cần thử giao diện, dùng `dotnet run --project src/CreatorFlow -- --demo`. Chế độ này bỏ qua cấu hình API và không ghi PostgreSQL.

### Chuẩn bị database riêng

Các bước dưới đây dành cho database **creatorflow_dev** trên máy dev. Kiểm tra đúng host, cổng, tên database và quyền ghi trước khi thao tác. Nếu đang dùng dữ liệu chung, dừng lại và chuẩn bị database riêng. Hướng dẫn seed cũ ở các mục sau áp dụng cho luồng khác.

1. Trên PostgreSQL local, chuẩn bị database trống tên `creatorflow_dev`. Chỉ thực hiện sau khi được phép. Dùng tài khoản PostgreSQL có quyền phù hợp trên database này.
2. Trên database mới trống đã được duyệt, áp dụng `database/01_schema.sql` rồi các script **04, 05, 06, 07, 08, 09, 10, 11** theo thứ tự, mỗi script một lần. Bỏ qua 02 và 03. Script 08 cung cấp bốn nền tảng. Script 11 tạo bảng nền tảng của dự án. Lệnh seed thủ công không tạo database hoặc chạy migration.
3. Trong terminal PowerShell riêng cho backend, cấu hình User Secrets của `src/CreatorFlow.Api` hoặc biến môi trường theo phiên. `ConnectionStrings__CreatorFlow` cần một host duy nhất là `localhost`, `127.0.0.1` hoặc `::1`, cổng PostgreSQL local và database `creatorflow_dev`. Không dùng tunnel, Render hay database dùng chung. Không lưu mật khẩu, chuỗi kết nối hay khóa JWT vào repository hoặc lịch sử lệnh.
4. Để chạy API, cấu hình `Jwt__Issuer`, `Jwt__Audience` và `Jwt__SigningKey` nếu chưa có. SigningKey phải là Base64 của ít nhất 32 byte ngẫu nhiên. Lệnh seed riêng chỉ cần cấu hình database. Tài khoản mẫu đã xác minh email nên không cần SMTP để đăng nhập.

### Tạo dữ liệu và chạy API

Từ thư mục gốc, dùng profile `http` của backend (Development). Chạy seed trong terminal tương tác:

```powershell
dotnet run --project src/CreatorFlow.Api --launch-profile http -- --seed-dev
```

Kiểm tra đích local hiển thị. Lần đầu, nhập ẩn và xác nhận một mật khẩu thử nghiệm riêng cho ba tài khoản. Không dùng lại mật khẩu cá nhân. Nhấn Esc để hủy trước khi ghi. Mật khẩu cần chữ hoa, chữ thường, số, ký tự đặc biệt, tối thiểu 8 ký tự và tối đa 72 byte UTF-8. Mỗi tài khoản lưu hash BCrypt riêng.

| Email | Quyền trong CreatorFlow Demo Project |
|---|---|
| owner@creatorflow.dev | Owner |
| manager@creatorflow.dev | Manager |
| creator@creatorflow.dev | Creator |

Seed tạo ba thành viên, 35 nội dung và 25 ý tưởng trong một transaction. Mốc hạn tính theo ngày UTC lúc seed. Dấu khởi tạo `CREATORFLOW_DEV_SEED_V1` trong `audit_logs` gắn Project với Owner. Chạy lại trên đúng bộ mẫu sẽ giữ thay đổi và mật khẩu. Nếu đã có người dùng hoặc Project chưa nhận diện, thiếu schema, sai membership hoặc thiếu nền tảng, lệnh sẽ dừng. Kiểm tra lại đích và script đã áp dụng. Không chạy chồng `02_seed.sql`, xóa dữ liệu hoặc chỉnh hash để khắc phục.

Khi seed hoàn tất, khởi động API trong chính terminal backend:

```powershell
dotnet run --project src/CreatorFlow.Api --launch-profile http
```

Sau khi seed lần đầu và trước khi chỉnh dữ liệu, có thể kiểm tra số lượng bằng `DevSeedDatabaseTests`. Ca này chỉ đọc, cần xác nhận đúng môi trường, `CREATORFLOW_TEST_CONNECTION_STRING` trỏ đến chính database dev và `CREATORFLOW_TEST_DEV_SEED=true` trong phiên test. Dùng bộ lọc `FullyQualifiedName~DevSeedDatabaseTests` để tách khỏi những ca PostgreSQL có ghi dữ liệu.

### Mở WinForms trỏ vào local

Dùng **terminal PowerShell mới**, từ thư mục gốc. Biến môi trường này ưu tiên hơn `appsettings.Local.json` và chỉ áp dụng cho phiên hiện tại cùng tiến trình con:

```powershell
$env:Api__BaseUrl = 'http://localhost:5080/'
dotnet run --project src/CreatorFlow
```

Đăng nhập bằng một email trong bảng và mật khẩu vừa tạo. Mở CreatorFlow Demo Project. Thử đổi tài khoản, kiểm tra Creator thấy việc được giao, Manager có thể duyệt và Owner giữ quyền quản lý. Đóng rồi mở lại ứng dụng trong cùng terminal để kiểm tra dữ liệu còn lưu. Nếu không kết nối được, kiểm tra API đang lắng nghe cổng 5080 và biến môi trường đã đặt đúng terminal. Đóng terminal để trở về cấu hình ban đầu. Không nhập thông tin dev vào máy chủ từ xa.

<a id="quick-dev"></a>
### Đăng nhập nhanh trên máy dev Windows

Trên Windows, dùng PowerShell 5.1 trở lên, .NET 10 SDK và PostgreSQL 15+ đang chạy trực tiếp tại `127.0.0.1:5432`. Không dùng tunnel hay máy chủ chung. Cần kết nối NuGet nếu chưa tải đủ gói. Từ thư mục gốc, chạy lệnh sau cho cả lần đầu và những lần sau.

```powershell
.\scripts\Start-CreatorFlowDev.ps1
```

1. Launcher build Debug và kiểm tra cấu hình dev riêng, rồi tìm kết nối local trong User Secrets của API. Nếu thiếu, nhập tên tài khoản PostgreSQL và mật khẩu ẩn. Tài khoản cần quyền tạo database nếu chưa có `creatorflow_dev`, hoặc quyền tạo bảng và ghi dữ liệu trên database trống. Launcher không cài phần mềm và không sửa User Secrets.
2. Kiểm tra đích và thao tác hiện trên terminal. Chỉ gõ `YES` nếu đây là PostgreSQL riêng trên máy. Enter để hủy. Launcher có thể tạo `creatorflow_dev` thông qua database bảo trì `postgres`, áp dụng 01 và 04–11 cho database trống rồi seed một lần. Nếu đã có schema đầy đủ và chỉ có danh mục chuẩn, launcher chỉ đề nghị seed.
3. Với database đã seed hợp lệ, launcher giữ dữ liệu và mật khẩu. Nếu thiếu thông tin mẫu đã lưu, nhập mật khẩu dùng chung khi seed ba tài khoản. Bản cũ thiếu riêng migration 11 vẫn có thể đăng nhập nhưng cài đặt nền tảng dự án cần được nâng cấp riêng. Launcher không tự nâng cấp database có dữ liệu.

Thông tin đăng nhập PostgreSQL nhập mới và tài khoản mẫu được mã hóa theo tài khoản Windows trong `%LOCALAPPDATA%\CreatorFlow` với tên `postgres_dev.clixml` và `creatorflow_dev.clixml`. Không chia sẻ hay commit các file này. Mật khẩu mẫu được tạo ngẫu nhiên khi khởi tạo mới. Khóa JWT chỉ dùng cho phiên Dev. Sau lần đầu có thể dùng shortcut **CreatorFlow Dev** nếu đã có.

**Khi gặp lỗi**

- Nếu kết nối thất bại, kiểm tra dịch vụ PostgreSQL, cổng, quyền và thông tin đã lưu. Khi cấu hình API trỏ ra ngoài local, launcher dừng. Không dùng thông tin của máy chủ chung để thiết lập.
- Nếu mất kết nối lúc khởi tạo, giữ nguyên `creatorflow_dev.pending.clixml` và chạy lại. Launcher kiểm tra trạng thái trước khi dùng lại mật khẩu tạm. Nếu schema dở dang, ghi lại tên script báo lỗi và nhờ người phụ trách kiểm tra các bước đã commit. Không chạy lại toàn bộ SQL hoặc xóa database.
- Nếu sai mật khẩu hoặc có cả file tạm và file chính, kiểm tra đúng tài khoản Windows và nguồn thông tin đăng nhập. Launcher không ghi đè file hoặc đặt lại mật khẩu.

Launcher build Debug vào bin/LocalDev và mở API Development tại `https://127.0.0.1:5187` với chứng chỉ riêng của phiên. API kiểm tra dấu seed trước khi client mở. Khi thấy **DEV LOCAL**, chọn vai trò rồi chọn dự án. Đăng xuất để đổi vai trò. Thay đổi sẽ được lưu vào PostgreSQL. Đóng cửa sổ để kết thúc phiên API riêng. Nếu cổng bận, đóng phiên dev cũ hoặc kiểm tra tiến trình đang giữ cổng. Không dùng lại API lạ. Nếu sai mật khẩu, kiểm tra thông tin đã lưu và đăng nhập thủ công. Nếu API dừng, mở lại shortcut.

Kiểm tra kết nối và lịch sau khi được phép bằng `.\scripts\Start-CreatorFlowDev.ps1 -Verify` khi phiên dev đã đóng. Lệnh chạy các test LocalDevSession với ba tài khoản, bao gồm thử đăng nhập sai. Không tự seed lại.

Để tắt, đóng phiên và chạy ứng dụng theo cách thường. Bản Release và --demo không có các nút nhanh. Khi gỡ tính năng, bỏ shortcut, script, LocalDevHost.cs, ApiClient.LocalDev.cs và LoginForm.LocalDev.cs, các nhánh Debug tương ứng trong hai Program.cs, AuthenticationApplicationContext, AuthApiFacade, LoginForm cùng các test riêng cho dev. Giữ lại tệp thông tin, dữ liệu và luồng seed.

## 1. Git có và không đồng bộ những gì?

GitHub đồng bộ:

- Source code C#.
- Các script trong `database/`.
- Cấu hình mẫu `src/CreatorFlow/appsettings.json`.
- Integration tests.

GitHub **không** tự động:

- Cài PostgreSQL trên máy thành viên.
- Tạo database `creatorflow`.
- Chạy schema hoặc seed data.
- Đồng bộ dữ liệu PostgreSQL giữa các máy.
- Đồng bộ username/password database.
- Tạo `appsettings.Local.json` chứa connection string riêng của từng máy.

Vì vậy, mỗi thành viên phải thiết lập database local một lần sau khi clone project.

## 2. Yêu cầu

- .NET 10 SDK.
- PostgreSQL 15 trở lên.
- pgAdmin, VS Code PostgreSQL extension hoặc lệnh `psql`.
- Tài khoản PostgreSQL có quyền tạo database và chạy schema.

Kiểm tra công cụ:

```powershell
dotnet --version
psql --version
```

Nếu PowerShell không nhận `psql`, vẫn có thể dùng Query Tool trong pgAdmin. Trên Windows, `psql.exe` thường nằm trong thư mục dạng:

```text
C:\Program Files\PostgreSQL\<version>\bin
```

## 3. Lấy source code

```powershell
git switch develop
git pull origin develop
```

Chỉ thực hiện bước này sau khi Pull Request chứa phần database foundation đã được merge vào `develop`.

## 4. Tạo database local

Database local chuẩn của dự án có tên:

```text
creatorflow
```

### Cách A — pgAdmin hoặc Database Explorer

1. Kết nối tới PostgreSQL server trên máy.
2. Mở menu tạo database mới.
3. Đặt tên database là `creatorflow`.
4. Owner có thể là tài khoản quản trị local, thường là `postgres`.
5. Lưu lại.

Hoặc mở Query Tool trên database `postgres` và chạy:

```sql
CREATE DATABASE creatorflow;
```

### Cách B — PowerShell với `createdb`

```powershell
createdb -h localhost -p 5432 -U postgres -W creatorflow
```

`-W` yêu cầu nhập password tương tác; password không xuất hiện trong command history.

Nếu database đã tồn tại, bỏ qua bước tạo mới. Không drop database chỉ để chạy lại hướng dẫn.

## 5. Tạo schema và dữ liệu phát triển

Các script phải chạy đúng thứ tự:

1. `database/01_schema.sql` — tạo enum, 22 bảng, index, function và trigger.
2. `database/02_seed.sql` — thêm dữ liệu phát triển mẫu.
3. `database/03_verify.sql` — kiểm tra cấu trúc và dữ liệu.

### Cách A — Query Tool

1. Chọn đúng database `creatorflow`.
2. Mở và chạy toàn bộ `database/01_schema.sql`.
3. Chỉ khi bước 2 thành công, chạy `database/02_seed.sql`.
4. Cuối cùng chạy `database/03_verify.sql`.

Kết quả quan trọng của file verify:

- `table_count` phải bằng `22`.
- Có các dòng seed cho users, projects, project members, platforms, plans, ideas và contents.

Các negative tests ở cuối `03_verify.sql` đang được comment. Không tự bỏ comment và chạy hàng loạt.

### Cách B — PowerShell với `psql`

Chạy tại thư mục gốc của repository:

```powershell
psql -h localhost -p 5432 -U postgres -W -d creatorflow -v ON_ERROR_STOP=1 -f database/01_schema.sql
psql -h localhost -p 5432 -U postgres -W -d creatorflow -v ON_ERROR_STOP=1 -f database/02_seed.sql
psql -h localhost -p 5432 -U postgres -W -d creatorflow -v ON_ERROR_STOP=1 -f database/03_verify.sql
```

`ON_ERROR_STOP=1` làm `psql` dừng ngay khi gặp lỗi, tránh tiếp tục chạy trên schema thiết lập dở dang.

## 6. Chọn tài khoản kết nối

### Cách đơn giản cho môi trường local

Có thể dùng user `postgres` của riêng máy developer. Không sử dụng tài khoản này cho production.

Mỗi thành viên dùng password PostgreSQL đã đặt trên máy mình. Password giữa các máy không cần giống nhau.

### Cách khuyến nghị — user riêng cho ứng dụng

Mở Query Tool bằng tài khoản quản trị và chạy trên database `creatorflow`. Tự thay password mẫu bằng password local mạnh:

```sql
CREATE ROLE creatorflow_app WITH LOGIN PASSWORD 'YOUR_LOCAL_PASSWORD';

GRANT CONNECT ON DATABASE creatorflow TO creatorflow_app;
GRANT USAGE ON SCHEMA public TO creatorflow_app;
GRANT SELECT, INSERT, UPDATE, DELETE
ON ALL TABLES IN SCHEMA public
TO creatorflow_app;
GRANT USAGE, SELECT
ON ALL SEQUENCES IN SCHEMA public
TO creatorflow_app;
```

Để các bảng/sequence được tạo sau này bởi tài khoản đang chạy migration cũng tự cấp quyền cho app user, chạy bằng chính tài khoản owner đó:

```sql
ALTER DEFAULT PRIVILEGES IN SCHEMA public
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO creatorflow_app;

ALTER DEFAULT PRIVILEGES IN SCHEMA public
GRANT USAGE, SELECT ON SEQUENCES TO creatorflow_app;
```

Không commit các câu lệnh có password thật.

## 7. Tạo cấu hình local

Tạo file:

```text
src/CreatorFlow/appsettings.Local.json
```

Nếu dùng user `postgres`:

```json
{
  "ConnectionStrings": {
    "CreatorFlow": "Host=localhost;Port=5432;Database=creatorflow;Username=postgres;Password=YOUR_LOCAL_PASSWORD"
  }
}
```

Nếu dùng user riêng:

```json
{
  "ConnectionStrings": {
    "CreatorFlow": "Host=localhost;Port=5432;Database=creatorflow;Username=creatorflow_app;Password=YOUR_LOCAL_PASSWORD"
  }
}
```

Lưu ý:

- Giá trị phải bắt đầu trực tiếp bằng `Host=...`; không thêm `ConnectionString=` phía trước.
- Không sửa `appsettings.json` để điền password.
- Không copy password của thành viên khác.
- `appsettings.Local.json` đã được `.gitignore` và không được force-add.

Kiểm tra Git đang ignore file:

```powershell
git check-ignore -v src/CreatorFlow/appsettings.Local.json
```

Kết quả phải trỏ tới rule `appsettings.Local.json` trong `.gitignore`.

### Cấu hình bằng biến môi trường

Thay cho file local, có thể đặt biến môi trường cho terminal hiện tại:

```powershell
$env:ConnectionStrings__CreatorFlow = "Host=localhost;Port=5432;Database=creatorflow;Username=YOUR_USERNAME;Password=YOUR_PASSWORD"
```

Biến môi trường có độ ưu tiên cao hơn file JSON. Không ghi lệnh có password thật vào tài liệu, script hoặc commit.

## 8. Build và kiểm tra kết nối

Sau khi tạo hoặc thay đổi `appsettings.Local.json`, phải build để file mới được copy vào test output:

```powershell
dotnet restore CreatorFlow.slnx
dotnet build CreatorFlow.slnx --nologo
dotnet test tests/CreatorFlow.IntegrationTests/CreatorFlow.IntegrationTests.csproj --no-build --nologo
```

Kết quả mong đợi:

```text
Build succeeded.
Total tests: 2
Passed: 2
```

Integration test sẽ:

1. Mở connection tới PostgreSQL.
2. Insert một Plan có mã ngẫu nhiên.
3. Đọc và so sánh bản ghi vừa tạo.
4. Xóa bản ghi thử nghiệm trong `finally`.

Test không giữ lại Plan thử nghiệm nếu cleanup thành công.

## 9. Lỗi thường gặp

### `28P01: password authentication failed`

Nguyên nhân thường gặp:

- Sai username hoặc password.
- Đổi password nhưng chưa cập nhật `appsettings.Local.json`.
- Đã sửa file local nhưng chạy test với `--no-build`, khiến test output vẫn giữ bản cũ.

Cách xử lý:

1. Kiểm tra username trong công cụ quản lý PostgreSQL.
2. Cập nhật file local.
3. Chạy lại `dotnet build CreatorFlow.slnx`.
4. Chạy lại test.

### `3D000: database "creatorflow" does not exist`

Tạo database theo mục 4 rồi chạy lại schema.

### `42P01: relation ... does not exist`

Đang kết nối đúng server nhưng schema chưa được tạo hoặc tạo nhầm database. Chạy `01_schema.sql` trên database `creatorflow`.

### Connection refused hoặc timeout

- Kiểm tra PostgreSQL service đang chạy.
- Kiểm tra `Host` và `Port`; port mặc định là `5432` nhưng máy có thể dùng port khác.
- Kiểm tra firewall nếu database không nằm trên localhost.

### Duplicate key khi chạy seed

`02_seed.sql` không được thiết kế để chạy lặp vô hạn trên cùng dữ liệu. Không xóa database hoặc dữ liệu đang dùng chung khi chưa được team đồng ý. Với database local mới, tạo lại database chỉ khi chắc chắn không có dữ liệu cần giữ.

## 10. Checklist cho thành viên mới

- [ ] Đã cài .NET 10 SDK.
- [ ] Đã cài và khởi động PostgreSQL 15+.
- [ ] Đã pull code mới nhất từ `develop`.
- [ ] Đã tạo database local `creatorflow`.
- [ ] Đã chạy `01_schema.sql` thành công.
- [ ] Đã chạy `02_seed.sql` thành công.
- [ ] `03_verify.sql` trả về 22 bảng.
- [ ] Đã tạo `src/CreatorFlow/appsettings.Local.json`.
- [ ] File local đang được Git ignore.
- [ ] Build thành công, không có error.
- [ ] Hai integration tests đều pass.

## Tài liệu tham khảo

- PostgreSQL — Creating a Database: https://www.postgresql.org/docs/18/manage-ag-createdb.html
- PostgreSQL — `createdb`: https://www.postgresql.org/docs/18/app-createdb.html
- Npgsql — Connection String Parameters: https://www.npgsql.org/doc/connection-string-parameters
