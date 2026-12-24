# Kế hoạch triển khai giao diện Việt–Anh và phản hồi Bảng sản xuất

**Đã duyệt kế hoạch.** Người dùng đã duyệt [yêu cầu](requirements.md), [báo cáo lỗi](../../bugs/develop-board-feedback/report.md) và chọn **phương án B**. Quyết định này thay thế đề xuất khóa kịch bản tại mục 4 của báo cáo. Bản làm việc vẫn sửa được theo quyền hiện hành. Bản gốc chỉ để xem.

## Cơ sở và phạm vi

Đối chiếu mã tại origin/develop lưu cục bộ, commit aca1dcf. Đường dẫn WinForms bên dưới tính từ src/CreatorFlow. API và Contracts lần lượt thuộc src/CreatorFlow.Api và src/CreatorFlow.Contracts. Tuân theo luồng Tài khoản, ngữ cảnh dự án và phân quyền trong [UX](../../CreatorFlow_UX.md), dùng [UI Style Guide](../../ui/creatorflow-ui-styleguide.html) cho bố cục và control chung.

Không triển khai ba tab chưa khả dụng, đồng bộ số liệu qua API nền tảng, thay đổi điều kiện nhập số liệu, dịch dữ liệu người dùng hay sinh lại nội dung AI. Không thêm bước duyệt kịch bản, lịch sử từng lần gõ, so sánh hoặc khôi phục phiên bản.

## Các bước và tiêu chí kiểm chứng

### 1. Xác nhận đúng mã nguồn trước khi sửa

- Workspace khi lập kế hoạch ở SCRUM-61, HEAD 567f0d1. Xác nhận nhánh Jira được chỉ định có mã tương ứng với develop đã đối chiếu. Giữ nguyên thay đổi cục bộ. Không tự tạo hay chuyển nhánh, pull hoặc sửa trên develop. Bỏ qua cây CreatorFlow/CreatorFlow lồng bên trong đã bị loại khỏi build theo CreatorFlow.csproj.
- Rà soát Forms, Controls, Theme, Services và ApiClients. Lập danh sách chuỗi hiển thị theo màn hình, gồm chữ tự vẽ, lỗi và thông báo động. Đánh dấu nơi đang dùng nhãn hiển thị để chọn hành động.
- **Đạt khi** mỗi nhóm trong requirements có vị trí xử lý và trường hợp kiểm tra. Nếu mã nhánh triển khai làm thay đổi đáng kể phạm vi, cập nhật kế hoạch và xin duyệt lại.

#### Kết quả rà soát tĩnh tại aca1dcf

Trong mã WinForms đang được biên dịch, tìm theo mẫu thấy 33 tệp có lệnh vẽ chữ, 41 tệp có gợi ý hoặc nhãn trợ năng, 19 tệp có hộp thông báo hoặc toast, 23 tệp có tham chiếu ex.Message hoặc error.Message. Các nhóm có thể trùng nhau. Cần phân biệt chuỗi hiển thị với dữ liệu và thông tin chẩn đoán.

| Điểm phụ thuộc vào chữ hoặc giá trị hiển thị | Cách kiểm tra sau khi dịch |
|---|---|
| Controls/ProjectSettingsControl.cs 125–132 so sánh tiêu đề để chọn tab và gắn sự kiện | Dùng khóa cố định. Chuyển sang English rồi mở Members và Invitations, kiểm tra cả khi thiếu quyền |
| Controls/NotificationPanelControl.cs 94 nhận diện danh sách rỗng bằng câu tiếng Anh | Dùng trạng thái danh sách. Đổi ngôn ngữ khi danh sách rỗng và khi có thông báo |
| Controls/AdminCatalogDialogs.cs 509, Controls/HandleReportDialog.cs 11 và Forms/ProjectSettings/ProjectMembersDialog.cs 344 đọc giá trị qua SelectedItem | Kiểm tra mã trạng thái và vai trò gửi đi giữ nguyên sau khi dịch nhãn |
| Controls/ContentLibrary/ContentLibraryControl.cs 655, 2938 và Controls/IdeaBank/IdeaBankControl.cs 835 đọc chuỗi của lựa chọn | Kiểm tra chữ trên bộ lọc và chú giải cùng đổi, giá trị truy vấn không đổi |

### 2. Tài nguyên ngôn ngữ và lựa chọn trên máy

- Tại Program.cs, thư mục Resources và Services, dùng ResourceManager và .resx có sẵn của .NET. Bản trung tính là tiếng Việt, bản en-US là tiếng Anh. Dùng khóa theo ngữ cảnh, câu hoàn chỉnh có tham số và dạng số ít, số nhiều. Không thêm package.
- Đọc lựa chọn vi-VN hoặc en-US từ tệp tùy chọn riêng trong LocalApplicationData của người dùng Windows trước khi mở form đầu tiên. Đặt culture hiển thị và định dạng, thông báo cho giao diện khi đổi. Tách định dạng máy đọc của API, SQL và dữ liệu lưu khỏi culture giao diện.
- Thiếu khóa tiếng Anh thì dùng tiếng Việt và ghi nhận tên khóa thiếu, tránh ghi dữ liệu người dùng. Tệp hỏng dùng tiếng Việt. Lỗi ghi vẫn áp dụng trong phiên và báo cho người dùng.
- **Đạt khi** hai bộ tài nguyên khớp khóa và tham số, đọc lại được lựa chọn sau khi mở lại, xử lý đúng tệp thiếu, hỏng và không ghi được.

### 3. Bộ chọn và đổi ngôn ngữ tại chỗ

- Forms/LoginForm, Controls/ProfileControl và các form chứa chúng dùng chung bộ chọn **Tiếng Việt / English**. Đặt góc trên phải khi đăng nhập và trong Tài khoản mở từ avatar. Giữ tên bản ngữ, nhãn, dấu chọn và thứ tự Tab.
- Cập nhật chữ, định dạng, vùng tự vẽ và bố cục trên control đang sống. Hủy đăng ký khi dispose. Màn hình mới và kết quả bất đồng bộ tra ngôn ngữ tại thời điểm hiển thị. Không khởi tạo lại phiên hoặc tự đóng hộp thoại.
- Giữ dự án, bộ lọc, lựa chọn theo ID, giá trị ngày, nội dung nhập dở và cờ chưa lưu. Giữ cơ chế xác nhận rời trang hiện có. Khi hủy rời trang, giữ nguyên bản nháp. Đổi ngôn ngữ không kích hoạt validation hay lưu nghiệp vụ.
- **Đạt khi** đổi hai chiều ở cả hai điểm vào, dùng được bằng bàn phím, không nhân đôi sự kiện, không mất dữ liệu hoặc đổi quyền.

### 4. Dịch toàn bộ ứng dụng theo nhóm

| Khu vực | Việc thực hiện | Kiểm chứng |
|---|---|---|
| Forms xác thực, chọn dự án, ProfileControl, thông báo, quản trị | Dịch nhãn, hướng dẫn, lỗi, xác nhận và trạng thái tải | Đi từ đăng nhập tới dự án với từng vai trò và tài khoản quản trị |
| Forms/Board, SidebarControl, TopHeaderControl, Theme, cài đặt và thành viên | Tách khóa điều hướng khỏi chữ hiển thị, dịch tìm kiếm, vai trò, lời mời và chú giải tab tắt | Tên cửa sổ, đường dẫn và mục sáng khớp trang sau khi đổi ngôn ngữ |
| Tổng quan, bảng, kho nội dung, ý tưởng, công việc, lịch và báo cáo | Dịch cột, thẻ, bộ lọc, loại nội dung, ưu tiên, trạng thái, số đếm và ngày | Giữ nguyên truy vấn, mã và giá trị ngày khi đổi cách hiển thị |
| ContentDetailPanel, ScriptEditorControl, kiểm duyệt, AI, số liệu | Dịch toàn bộ tab, nút, nhãn trường, lỗi và thông báo động | Không lộ mã enum, không ghép song ngữ, giữ nguyên kịch bản và kết quả AI |
| ApiClients, Services và nơi hiển thị lỗi | Ánh xạ mã lỗi đã biết sang tài nguyên, dùng câu an toàn cho lỗi lạ, không dịch bằng so khớp văn bản tự do | Kiểm tra lỗi quyền, xác thực, timeout, quota và phản hồi đến sau khi đổi ngôn ngữ |

Rà cả PlaceholderText, tooltip, tên trợ năng, MessageBox, toast, chữ vẽ bằng Graphics và dữ liệu hiển thị từ API. Nếu thiếu mã lỗi cần thay hợp đồng ngoài phạm vi đã nêu, báo lại trước khi mở rộng.

### 5. Điều hướng, kho nội dung và ô AI

- **Cài đặt dự án** — Forms/Board/BoardForm.Projects.cs, BoardForm.Designer.cs và SidebarControl. Khi trang thực sự mở, đồng bộ khóa Project Settings, đường dẫn và tiêu đề đã dịch từ cả hai điểm vào. Kiểm tra quay lại bảng và hủy chuyển trang.
- **Ngân hàng ý tưởng** — thêm nút phụ tại đầu cột Ý tưởng, nối vào luồng mở ngân hàng hiện có trong BoardForm. Giữ nút + và dự án hiện hành. Kiểm tra khi mở bảng chi tiết, thu hẹp cửa sổ và có dữ liệu chưa lưu.
- **Kho nội dung** — BoardForm.cs, BoardForm.ContentLibrary.cs và Controls/ContentLibrary. Sau khi tạo thành công từ thanh trên, nếu kho vẫn mở, chạy lại truy vấn hiện tại. Nút Làm mới dùng cùng đường xử lý. Giữ bộ lọc và sắp xếp, bỏ phản hồi cũ theo trang, dự án, phiên và thứ tự truy vấn. Kiểm tra tạo, hủy, mục bị lọc, đổi dự án và tải lại thất bại. Khi tải lỗi sau tạo, báo đã tạo để tránh gửi trùng.
- **Ô AI** — ScriptEditorControl thêm nhãn và gợi ý theo requirements. Kiểm tra khi rỗng, có kết quả, chỉnh sửa, chèn, thay thế và đóng. Không chèn chữ gợi ý hoặc tự lưu kết quả.

### 6. Thống nhất kiểm duyệt và sửa bố cục

- Trong BoardForm.cs, chỉ với thẻ REVIEW, đưa hai mũi tên về cùng luồng mở ReviewDecisionDialog cho người có quyền. Bấm thân thẻ vẫn xem chi tiết. Giữ các bước chuyển khác và kiểm tra quyền tại Service. Chặn gửi lặp trong lúc xử lý.
- Trong ReviewDecisionDialog.cs và Designer, bố trí tiêu đề, mô tả, phản hồi, lỗi và hàng nút theo chiều cao chữ và DPI. Cho xem đủ tiêu đề dài, dùng nhãn đơn ngữ.
- **Đạt khi** cả hai hướng cho cùng lựa chọn, hủy không ghi, từ chối thiếu lý do bị chặn, từ chối hợp lệ về EDITING, gửi lại tạo Review mới, duyệt sang READY. Người thiếu quyền không quyết định được. Không mất lịch sử hoặc che nút.

### 7. Phương án B — lưu bản gốc khi chuyển sang Sản xuất

**Mốc chốt** là lần chuyển SCRIPT → PRODUCTION thành công đầu tiên. Bản gốc là nội dung đã lưu trên máy chủ tại thời điểm chuyển. Không coi đây là một quyết định Review mới.

- **PostgreSQL** — chuẩn bị script bổ sung trong database theo số kế tiếp còn trống, đồng bộ 01_schema.sql và kiểm tra schema. Đề xuất thêm cột text nullable tên script_snapshot vào content_status_history. Tận dụng mã nội dung, thời gian và người chuyển đã có. NULL biểu thị không có bản chụp, chuỗi rỗng biểu thị có chụp nhưng kịch bản trống. Không sao chép ngược dữ liệu hiện tại vào lịch sử cũ.
- **Ghi nguyên tử** — API Services/Workflow/WorkflowService.cs và Repositories/Workflow/WorkflowRepository.cs. Giữ kiểm tra quyền, trạng thái nguồn và giao dịch ChangeStatusAsync. Lấy script từ chính hàng contents vừa cập nhật bằng RETURNING và truyền vào InsertHistoryAsync cho đúng bước chuyển. Dùng tham số Npgsql. Ghi lịch sử thất bại phải hoàn tác cả chuyển trạng thái. Không cập nhật lại bản chụp khi lưu bản làm việc, từ chối hay gửi lại.
- **Đọc có kiểm soát** — API Models, Repositories và Services/ContentDetail, Contracts/ContentDetail/ContentDetailContracts.cs. Trả bản gốc cùng thời điểm chốt qua luồng đọc kịch bản đã kiểm tra quyền. Chỉ lấy mốc chuyển đầu tiên theo nội dung, không trả toàn văn trong danh sách lịch sử chung. Không nhận bản gốc từ yêu cầu lưu. Giữ kiểm tra phiên bản của bản làm việc.
- **WinForms** — ApiClients/ApiClient.ContentDetail.cs, Services/Backends, ScriptEditorControl và nơi gọi chuyển giai đoạn. Cho xem **Bản làm việc / Working copy** và **Bản gốc khi vào sản xuất / Original at production start** trong tab Kịch bản. Bản gốc chỉ đọc, không cho chèn AI hoặc lưu. Chuyển qua lại giữ bản nháp. Nếu đang sửa chưa lưu cùng nội dung, yêu cầu lưu thành công hoặc hủy chuyển giai đoạn. Không tự lưu.
- **Dữ liệu đặc biệt** — nội dung cũ hoặc tạo thẳng ở giai đoạn sau chưa từng qua mốc chốt hiển thị “Chưa có bản gốc / No original available”. Không dựng lại bản gốc. Giữ quyền sửa bản làm việc hiện có, kể cả sau khi bị trả về Hậu kỳ, và giữ khóa Published/Archived.
- **Đạt khi** lưu A, chuyển sang Sản xuất, sửa thành B, từ chối, sửa thành C rồi gửi lại vẫn xem được A sau khi mở lại. Kiểm tra bản rỗng, dữ liệu cũ, hai yêu cầu chuyển đồng thời, lưu đồng thời, lỗi giữa giao dịch và truy cập chéo dự án. Chỉ lần chuyển thành công tạo mốc. Không rò kịch bản qua lịch sử.

### 8. Kiểm chứng và phát hành

- Chuẩn bị kiểm tra tài nguyên, định dạng, quyền, chuyển trạng thái, lưu và đọc bản gốc trong tests/CreatorFlow.Api.Tests và tests/CreatorFlow.IntegrationTests theo cấu trúc sẵn có. Rà diff, SQL tham số hóa, tệp tài nguyên và dữ liệu nhạy cảm.
- Trước mọi build, test, chạy ứng dụng hoặc truy cập API/DB, trình kịch bản, kết quả mong đợi và rủi ro theo post-change-test-workflow rồi dừng chờ duyệt. Xin phép riêng cho đúng môi trường PostgreSQL trước khi áp dụng script hoặc ghi dữ liệu. Duyệt kế hoạch không cấp quyền chạy migration.
- Sau khi được phép, build CreatorFlow.slnx, chạy kiểm tra liên quan và đối chiếu 9 ảnh ở cả hai ngôn ngữ, DPI 100%, 125%, 150%. Bao gồm chuyển trang, mất kết nối, hủy, quyền và giao dịch ở các bước trên. Giai đoạn test chỉ ghi nhận. Nếu lỗi, hoàn tất phần an toàn còn lại và báo cáo trước khi sửa.
- Thứ tự triển khai dự kiến là schema bổ sung → API → WinForms. Nếu cần lùi phiên bản, giữ dữ liệu đã chụp và tạm dừng chuyển sang Sản xuất khi API cũ không ghi được bản gốc. Không tự phát hành, tạo PR hoặc cập nhật Jira.
