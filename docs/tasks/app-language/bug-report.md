# SCRUM-83 — Build WinForms và tài nguyên Việt–Anh

**Trạng thái** Chờ duyệt sửa. Phạm vi kiểm tra là working tree SCRUM-83 trên nền aca1dcf. Trong đợt kiểm thử không sửa mã nguồn.

## Kết quả và cách tái hiện

- Chạy `dotnet build CreatorFlow.slnx -m:1 -v:minimal`. MSBuild báo 1 lỗi, 52 cảnh báo. Client WinForms không biên dịch được. Không chạy bản cũ để đánh giá UI.
- Test riêng dự án CreatorFlow.Api.Tests với `--no-build` và bộ lọc `FullyQualifiedName~ContentDetailServiceTests|FullyQualifiedName~WorkflowServiceTests` đạt 92/92.
- Khởi tạo PostgreSQL 18 tạm, xác minh thư mục cụm, tên database scrum83_test_510454ce34, role scrum83_test, 127.0.0.1 cổng 56439 và 0 bảng public. Nạp schema từ HEAD trước thay đổi. Xác minh chưa có cột, chạy database/10_script_snapshot.sql và xác nhận có một cột script_snapshot kiểu text cho phép NULL.
- ScriptSnapshotPersistenceTests đạt 3/3. Hai yêu cầu chuyển đồng thời chỉ thành công một lần, sửa bản làm việc không đổi bản gốc có chữ hoặc trống. Lỗi khóa ngoại ở lịch sử hoàn tác cả trạng thái và bản chụp. Đã dừng và dọn cụm tạm. Không dùng database hiện có.

## Lỗi chặn build

Tại src/CreatorFlow/Controls/ProfileControl.cs dòng 54, RefreshAccountLabel gọi Ui.Label(profile.AccountStatus). Trình biên dịch báo CS1503 vì đối số có kiểu AccountStatus trong Models/Enums/AccountStatus.cs, còn Ui.Label ở Ui.cs dòng 112 nhận string. Các giá trị enum là Active, Locked, Disabled. Ánh xạ hiện tại ở Ui.cs dòng 222–224 dùng ACTIVE, LOCKED, DISABLED nên gọi ToString() đơn thuần cũng sẽ để lọt tên tiếng Anh vào giao diện tiếng Việt.

Đề xuất ánh xạ tường minh ba giá trị enum sang khóa tài nguyên tương ứng tại lớp trình bày, có giá trị dự phòng an toàn. Giữ nguyên enum và hợp đồng API. Xác minh cả ba trạng thái khi đổi ngôn ngữ, không ghi lại dữ liệu hồ sơ.

## Khóa tài nguyên xung đột

Hai tệp src/CreatorFlow/Resources/Strings.resx và Strings.en-US.resx có 1.030 khóa mỗi tệp nhưng mỗi tệp phát sinh 22 cảnh báo MSB3568. Lần rà XML chỉ so khớp phân biệt hoa thường. MSBuild bỏ qua khóa thứ hai của các cặp chỉ khác hoa thường. Ví dụ CURRENTPROJECT và CurrentProject mang hai nghĩa khác nhau. Ui.T có thể trả câu lỗi chung khi thiếu khóa. Kiểm tra hai bộ tài nguyên sau biên dịch có thể bỏ sót khi cùng mất một nhóm khóa.

Các nhóm bị trùng gồm Actions, AIAssistant, Assigned, Cancelled, Completed, CreatedBy, CurrentProject, DisplayName, InProgress, Members, New, PlanCode, PlanName, Platforms, Project, References, Reports, Role, Status, Title, Total và Updated.

Đề xuất đổi khóa của tiêu đề nhóm và tiêu đề cột theo ngữ cảnh, đồng bộ cả hai tệp, Ui.Key và vị trí sử dụng. Bổ sung kiểm tra XML nguồn với StringComparer.OrdinalIgnoreCase. Không thay mã điều hướng, quyền hay dữ liệu lọc. Kiểm tra lại build không còn MSB3568 và đối chiếu lời gọi với tài nguyên đã đóng gói.

## Cảnh báo khác và phần cần kiểm tra lại

- CS0168 tại Controls/ScriptEditorControl.cs dòng 486 do không còn sử dụng biến ex khi báo xung đột. Đề xuất bỏ tên biến, giữ nguyên kiểu bắt lỗi và luồng xử lý.
- Còn 3 CS8602, 3 CS0067 và 1 CS8524. Chưa xác định đây là lỗi phát sinh từ SCRUM-83. Không tự sửa ngoài phạm vi.
- Sau khi sửa cần build lại, chạy test tài nguyên và các test client liên quan. Kiểm tra đăng nhập, hồ sơ, đổi Việt–Anh, giữ dữ liệu, điều hướng, kho nội dung, kịch bản, AI và hai mũi tên kiểm duyệt tại DPI 100%, 125%, 150%. Chưa kiểm chứng các bước này, cả luồng gửi lại kiểm duyệt trên giao diện.

## Kết quả kiểm tra lại ngày 23/12/2026

Build thành công, còn 3 CS8602 và 3 CS0067. Các nhóm đã chọn đạt 81/81 phía client, 92/92 phía API và 3/3 cho lưu bản gốc PostgreSQL. Đã đối chiếu đường dẫn máy chủ, địa chỉ loopback, cổng, tài khoản thử, tên database và schema trống trước khi nạp schema cũ và chạy migration 10. Cột script_snapshot chuyển từ chưa có sang text nullable. Đã dừng và dọn các cụm thử.

Trên WinForms với Owner Demo, đăng nhập giữ email khi đổi ngôn ngữ và lần mở sau nhớ English. Quản lý dự án chọn đúng Cài đặt dự án. Liên kết mở đúng kho ý tưởng. Tạo mới khi đang ở kho nội dung làm số mục tăng từ 2 lên 3, Refresh giữ đủ 3. Hai mũi tên ở Review đều mở ReviewDecisionDialog. Tiêu đề dài xuống ba dòng, từ chối thiếu lý do bị chặn. Đã chuyển CNT-001 từ Script sang Production, thấy nhãn và hướng dẫn bản nháp AI, xem bản gốc chỉ đọc trong khi sửa B, lưu B và mở lại bản gốc vẫn thấy A. Sau khi đổi về tiếng Việt và mở lại chi tiết vẫn thấy B. Số liệu chưa xuất bản có giải thích giới hạn nhập.

## Lỗi giao diện mới chờ duyệt

1. Chuyển Việt sang Anh tại đăng nhập, tiêu đề cửa sổ ngoài vẫn là Đăng nhập. AuthenticationHostForm.cs dòng 52 sao chép tiêu đề khi gắn trang. Khi chuyển Anh sang Việt trong hồ sơ rồi quay lại bảng và mở chi tiết đã dùng, Open idea bank, Save changes và Close vẫn là tiếng Anh. KanbanColumnControl.cs dòng 77, ContentDetailPanel.Designer.cs dòng 128 và ContentDetailPanel.cs dòng 129 gán chữ lúc khởi tạo. Cần cập nhật tiêu đề, liên kết và nút khi đổi ngôn ngữ, tính lại vị trí liên kết và giữ nguyên bản nháp.
2. Cây trợ năng tiếng Anh còn Mật khẩu và Đăng nhập ở LoginForm.Designer.cs dòng 191, 230, Tìm kiếm toàn cục ở TopHeaderControl.cs dòng 141 và Chọn Project ở SidebarControl.cs dòng 114, 155. Cần cập nhật AccessibleName cùng nhãn hiển thị. ScriptEditorControl.cs dòng 198 cũng cung cấp mô tả bản gốc trống khi đã có chữ. Chỉ cung cấp mô tả trống khi thực sự rỗng.
3. Ngày trên thẻ là 30/12 dù chi tiết hiển thị 12/30/2026. Kho ý tưởng và bộ lọc kho nội dung vẫn hiển thị 23/12/2026 ở tiếng Anh. KanbanCardControl.cs dòng 410, IdeaBankControl.cs ở bảng và danh sách, ContentLibraryControl.cs dòng 704 và 2375 cố định ngày trước tháng. Đề xuất định dạng theo ngôn ngữ ở cả phần vẽ và chú thích, giữ nguyên giá trị và truy vấn.
4. Màn hình chọn và chuyển dự án đưa thẳng OWNER vào giao diện qua ProjectPickerControl.cs dòng 266, 292 và ProjectSwitcherControl.cs dòng 65. Dùng Ui.Label ở phần hiển thị, giữ mã quyền gốc. Rà cả câu báo lỗi tải chi tiết viết trực tiếp bằng tiếng Việt tại ProjectSettingsControl.cs dòng 453, mới phát hiện tĩnh.
5. Mở hồ sơ từ kho nội dung vẫn thấy kho được chọn. BoardForm.OpenProfileAsync đổi tiêu đề nhưng không bỏ chọn mục trước. Đề xuất bỏ chọn khi xem hồ sơ, kiểm tra điều hướng trở lại và hủy chuyển trang.

Khi đóng hộp thoại duyệt, vị trí cuộn ngang từ 83 hoặc 100 về 17 trong hai lượt. BoardForm.cs trả về ngay khi hủy, chưa xác định nguyên nhân cuộn. Cần tách ảnh hưởng của focus và AutoScroll trước khi đề xuất sửa.

Phạm vi đề xuất chỉ ở WinForms. Rủi ro gồm lệch bố cục, mất dữ liệu đang nhập hoặc thay mã lọc nếu dùng nhãn làm giá trị. Kiểm tra lại hai chiều, ngày dễ nhầm, tên trợ năng, vai trò và bản nháp. Chưa kiểm đủ ba mức DPI, các vai trò còn lại, luồng từ chối rồi gửi lại trên UI, mất kết nối và AI thật. Chưa sửa các lỗi mới trong giai đoạn kiểm thử.

## Kiểm tra sau khi sửa giao diện và mở rộng bộ test

Build đạt, còn 6 cảnh báo cũ. Client đạt 108/115, API đạt 92/92 và PostgreSQL đạt 3/3. Tổng cộng 203/210, không tính trùng các lượt chạy lại. Đã kiểm tra thư mục, máy chủ, cổng, tài khoản và database trống trước migration 10. Đã dừng và dọn cụm thử.

WinForms với Owner Demo đã đổi Việt → Anh, giữ email, cập nhật tiêu đề và tên trợ năng đăng nhập, tìm kiếm và chọn dự án. Vai trò hiện Owner. Đóng kiểm duyệt sau khi bấm mũi tên trái giữ thanh cuộn ở 83. Ngày trên bảng là 12/30 và hai kho dùng tháng trước ngày. Lọc Has due date giữ đúng thẻ có hạn, còn 1/2 mục. Mở hồ sơ bỏ chọn kho. Đổi về tiếng Việt hiện 30/12, Mở ngân hàng ý tưởng, Lưu thay đổi và Đóng. Chưa kiểm đủ DPI và vai trò, chưa thử lại toàn bộ vòng từ chối và gửi lại.

### Lỗi mới chờ duyệt trong ContentLibraryTests

Chạy lại bằng dotnet test tests/CreatorFlow.IntegrationTests --no-build --filter FullyQualifiedName~ContentLibraryTests trên máy en-US. Có 7/8 test thất bại lặp lại.

- Trong tests/CreatorFlow.IntegrationTests/ApiClients/ContentLibraryTests.cs, RunSta không chọn văn hóa cho luồng thử. FindItem dòng 269 so khớp chính xác theo chữ. Các dòng 71, 121, 147, 196, 227 tìm nhãn tiếng Việt trong danh sách tiếng Anh nên Single không tìm được phần tử. Ngay cả tiếng Việt cũng đã đổi “Có deadline” thành “Có hạn hoàn thành”.
- Dòng 105 mong “Không tìm thấy” nhưng nhận “No matching content.”. Dòng 246 tìm “Content” trong “Loading project content…”. Chạy riêng hai test xác nhận các chuỗi này. ContentLibraryControl.cs dòng 1191, 1196, 1549 và 1586 đang sử dụng tài nguyên dịch.
- Đề xuất giới hạn sửa trong bộ test. Chạy từng tình huống với vi-VN và en-US trên luồng STA, tìm tùy chọn theo giá trị nghiệp vụ hoặc nhãn tương ứng, đối chiếu thông báo theo từng ngôn ngữ. Giữ nguyên xác nhận số lượng, thứ tự, mã bản ghi và trạng thái lỗi. Không đổi ứng dụng để khớp chuỗi cũ. Các bước sau điểm test dừng vẫn có thể phát hiện lỗi nghiệp vụ nên cần chạy lại đủ hai ngôn ngữ.

## Kiểm tra lại sau khi cập nhật ContentLibraryTests

Tám tình huống chạy riêng trên vi-VN và en-US đều đạt (16/16). Các nhóm đã chọn đạt 123/123 client, 92/92 API và 3/3 PostgreSQL, tổng cộng 218/218. Build tăng dần thành công. Đã xác nhận đúng database thử trống trước khi chạy migration 10, sau đó dừng và dọn cụm thử.

Trên WinForms với Manager Demo, thẻ dự án hiển thị Quản lý. Kho tiếng Việt sắp xếp đúng Alpha, TikTok, Zulu và chiều ngược lại. Tìm sCruM-83 trả hai mục. Tìm no-result-83 hiển thị thông báo không có kết quả. Xóa lọc trả đủ ba mục. Sau khi chuyển sang English, lọc Ready chỉ còn Zulu. Đã chuyển về tiếng Việt.

### Đã sửa và kiểm tra — ba nhãn sắp xếp chưa dịch

Ở tiếng Việt, vào Kho nội dung và mở danh sách Mới thêm. Ba mục Creator, Deadline và Tag vẫn hiện tiếng Anh. ContentLibraryControl.cs dòng 1199–1202 truyền trực tiếp chuỗi tiếng Anh vào TextFilterOption. Các test sắp xếp trước đó chỉ chọn Tiêu đề nên không kiểm tra ba mục này.

Đề xuất dùng Ui.T với các khóa Creator, DueDate và Tag đã có để hiển thị Người sáng tạo, Hạn hoàn thành và Thẻ. Giữ nguyên giá trị creator, deadline và tag để không ảnh hưởng truy vấn và thứ tự. Bổ sung kiểm tra toàn bộ nhãn sắp xếp ở cả hai ngôn ngữ và kiểm tra chiều rộng danh sách. Chưa sửa giao diện trong lúc kiểm thử.

Sau khi duyệt, đã áp dụng ba khóa trên. Library_SortOptions_DisplayAllLabelsInSelectedLanguage đối chiếu cả tám chuỗi theo thứ tự ở vi-VN và en-US. Build thành công với 6 cảnh báo. Các nhóm đã chọn đạt 125/125 client (18/18 Kho nội dung), 92/92 API và 3/3 PostgreSQL. Đã xác minh database thử trống trước migration và dọn cụm thử sau khi dừng.

Hai cửa sổ WinForms chạy riêng ContentLibraryControl từ bản build đều hiện đủ tám nhãn, không cắt chữ ở kích thước đã thử. Chọn Hạn hoàn thành hoặc Due date tăng dần đều hiện Zulu (26/12) trước Alpha (30/12). Chưa kiểm tra lại với tài khoản Creator hoặc các mức DPI khác.

### Đã sửa và kiểm tra — bảng trống khi nạp trước khi hiện cửa sổ

Trong cửa sổ thử, thêm ContentLibraryControl vào Form rồi gọi SetContents với hai mục trước Application.Run. Cả hai ngôn ngữ đều báo hai mục nhưng bảng trống đến khi đổi tiêu chí sắp xếp. Chưa xác nhận lỗi trong luồng tải qua API của BoardForm.

RenderRows tạo các dòng và gọi PerformResponsiveLayout. ContentLibraryControl.cs dòng 858 chỉ bố trí các dòng khi rows.Visible là true. Khi Form cha còn ẩn, thuộc tính này trả về false. Nếu kích thước không đổi khi hiện cửa sổ thì chưa có lượt bố trí lại cho các dòng.

Sau khi duyệt, phần bố trí kiểm tra số dòng thay vì phụ thuộc vào trạng thái hiển thị của cửa sổ cha. Không phát sinh truy vấn. Bốn ca Library_FirstDisplay_ShowsRowsWithoutFilterChange kiểm tra kích thước và vùng hiển thị khi nạp trước hoặc sau khi hiện Form ở vi-VN và en-US.

Ngày 24/12/2026, build thành công với 6 cảnh báo. Đạt 129/129 client, 92/92 API và 3/3 PostgreSQL trên database thử được xác minh trống trước migration. Đã dọn các thư mục tạm. Cả hai cửa sổ WinForms thử độc lập đều hiện Zulu và Alpha ngay khi mở với cùng dữ liệu nạp trước như lần tái hiện.

### Đã sửa và kiểm tra — nội dung dòng bị cắt khi lọc từ hai mục còn một

Trong hai cửa sổ trên, chọn Kịch bản ở vi-VN hoặc Ready ở en-US. Bộ đếm báo đúng 1/2 nhưng tiêu đề, trạng thái và nút mở chi tiết của dòng duy nhất bị cắt ở cạnh dưới. Xóa lọc khôi phục hai dòng đầy đủ. Chưa kiểm chứng trên phiên đăng nhập thật.

Trong ContentLibraryControl.cs, ApplyColumnGeometry được gọi ở dòng 871 trước khi rows.SetBounds và ResumeLayout cập nhật chiều cao bảng. Phương thức này ưu tiên Height hiện tại thay cho rowHeight ở dòng 1913. Khi bảng co lại, các ô và nút còn căn giữa theo chiều cao cũ. Test mới kiểm tra khung dòng khi mở, chưa kiểm tra vị trí các ô sau lọc.

Đã dùng rowHeight để căn nhãn, ảnh đại diện và nút. Hai ca Library_FilterToOneRowAndClear_KeepsCellsAndButtonCentered kiểm tra giới hạn và tâm dọc của các ô khi lọc 2 → 1, thu hẹp cửa sổ và khôi phục 2 dòng ở vi-VN và en-US.

Ngày 24/12/2026, build thành công với 6 cảnh báo. Các nhóm đã chọn đạt 131/131 client, 92/92 API và 3/3 PostgreSQL. Đã xác nhận database thử trống trước migration và dọn cụm sau khi dừng.

Kiểm tra WinForms với dữ liệu mẫu cho thấy Alpha khi chọn Kịch bản và Zulu khi chọn Ready đều hiện đủ chữ và nút. Xóa lọc trả đủ hai dòng ở cả hai bản. Bản tiếng Anh giữ đúng bố cục khi phóng to và khôi phục cửa sổ. Bản tiếng Việt hiển thị đủ dòng cuối khi cuộn hết danh sách 12 mục.

## Rà soát mở rộng ngày 24/12/2026 — đã sửa và kiểm tra 13 màn hình

Đã mở 19 màn hình và hộp thoại của bản Debug trong cửa sổ thử WinForms ở vi-VN và en-US. Dữ liệu mẫu gồm dự án Demo, nội dung CNT-001 — Alpha, ý tưởng nháp, công việc ưu tiên thấp và dịch vụ AI chưa cấu hình. Không gửi dữ liệu, không dùng tài khoản thật. Các kết quả dưới đây ghi nhận ở trạng thái đã mở, chưa bao phủ mọi quyền, DPI hay phản hồi API.

### Bố cục và khả năng đọc

| Màn hình | Cách tái hiện và bằng chứng | Nguyên nhân và hướng xử lý |
|---|---|---|
| Giao việc, cả hai bản | Mở cho CNT-001 — Alpha. Không đọc được mã và tên dưới tiêu đề dù AssignContentDialog.cs:52 đã gán chuỗi. | AssignContentDialog.Designer.cs:46–64 đặt tiêu đề ở y=24 và phụ đề ở y=52. Dòng 81 trong code đổi sang FontAuthTitle khiến vùng chữ chồng nhau. Tính vị trí phụ đề và các phần dưới theo chiều cao chữ. |
| Xóa dự án, EN | Xem cảnh báo cho Demo. Nút bị cắt sau “Delete permane”. Không bấm xác nhận. | ProjectModalForm.cs:99 cố định chiều rộng 132. Đo nhãn và chừa khoảng đệm, giữ nút khóa khi chưa nhập đúng tên. |
| Khôi phục dự án, VI | Tên ngắn Demo vẫn làm câu hướng dẫn kết thúc ở “sa…”. | RestoreProjectDialog.cs:8–14 dùng vùng thân 112 và AutoEllipsis. Đo đoạn xuống dòng theo chiều rộng thực. |
| Tạo gói dịch vụ, cả hai bản | Nút lưu lấn vào phần trái nút hủy. | AdminCatalogDialogs.cs:90–105 đặt nút rộng 110 tại W−200 và nút tiếp theo ở W−110, chồng 20 đơn vị. Dùng hàng nút có khoảng cách và kiểm tra cả chế độ sửa. |
| Báo cáo dự án, VI | Cửa sổ thử 1240 × 815 cắt phần cuối công thức tương tác, phóng to hiện đủ. | ProjectReportsControl.cs:89–99 đặt nhãn AutoSize trong vùng cao 72. Cho phép xuống dòng và đo lại khi đổi kích thước. |

### Ngôn ngữ và định dạng

| Màn hình | Quan sát | Điểm cần sửa |
|---|---|---|
| Trợ lý AI | EN vẫn có hướng dẫn và gợi ý nhập thẻ bằng tiếng Việt. VI trộn Idea, Content, Tags. | AiAssistantControl.cs:92,216 dùng hai chuỗi cố định. Dùng tài nguyên theo ngôn ngữ. |
| Lịch xuất bản | EN hiện Bộ lọc khi chưa lọc, T2–CN ở tháng và tuần, T5 và 24/12/2026 ở ngày. | CalendarControl.cs trong nhánh không có tiêu chí và dòng 277, CalendarGridView.cs:26. Dịch nút, ngày và thứ, giữ thứ tự tuần. |
| Ngân hàng ý tưởng và Thêm ý tưởng | EN hiện Nháp trên hàng và trong hộp thoại. Danh sách lọc có Đã chuyển Content, Lưu trữ. Ví dụ thẻ vẫn bắt đầu bằng VD. | IdeaBankControl.cs:1489,1872 và IdeaEditDialog.cs:460 dùng IdeaRules.StatusLabel với nhãn tiếng Việt cố định ở IdeaRules.cs:66–71. Dịch nhãn ở UI và ví dụ ở IdeaEditDialog.Designer.cs:114. |
| Việc của tôi | VI hiện My Tasks, DEADLINE, Deadline, LOW. EN hiện hạn 26/12/2026 trong bảng trong khi ô ngày dùng tháng trước. | MyTasksControl.cs:455,668 và GetPriorityBadge, MyTasksControl.Designer.cs:198,290, UITheme.GetPriorityStyle. Dịch chữ hiển thị và định dạng ngày theo lựa chọn giao diện. |
| Báo cáo dự án | Hai bản đều hiện Theo Content, Theo Creator, Theo Platform. VI còn Creator & Project và Overdue. | ProjectReportsControl.cs:23–25,140 và Strings.resx khóa CompletedPublishedAndOverdueContentByCreator. Tách tên nút khỏi mã nhóm. |
| Giao việc | Cả hai bản đều hướng dẫn bằng tiếng Việt pha Tick, Creator, Project, deadline. | AssignContentDialog.Designer.cs:92. Dịch cả câu và đo chiều cao sau khi dịch. |
| Tái sử dụng nội dung | EN hiện “Dịch vụ AI chưa được cấu hình.” | RepurposeDialog.cs:206–208 dùng NotConfiguredAiService.Message. Chọn thông báo theo ngôn ngữ tại UI. |
| Tạo dự án | VI hiện OWNER trên thẻ xem trước. | Strings.resx:830 và CreateProjectDialog.cs:198. Dùng tên vai trò đã dịch cho cả trường hợp có mô tả. |
| Xử lý báo cáo vi phạm | Cả hai bản hiện IN_REVIEW. | HandleReportDialog.cs:11,44 dùng mã làm nhãn và đọc lại SelectedItem. Tách nhãn và giá trị trả về. |

### Giới hạn và kiểm thử sau sửa

Chưa thấy lỗi trong phần đã xem của Tổng quan, Thông báo trống, Tạo nội dung, Kiểm duyệt, Mở dự án và Lưu trữ dự án. Khi so sánh hai hộp thoại chung luồng, phần tự vẽ có thể dùng ngôn ngữ được đặt sau. Đã chạy lại riêng vi-VN và xác nhận Vừa, Video ngắn và thẻ Mở dự án hiển thị đúng. Sprint 26 là giá trị trong danh sách đợt, không tự đổi mã.

Chỉ rà mã ở các danh sách quản trị. AdminPlansControl.cs:117,207, AdminReportsControl.cs:103, AdminUserManagementControl.cs:105 và AdminCatalogDialogs.cs:465 có các mã trạng thái cần kiểm tra thêm. Chưa xác minh trực tiếp các màn hình cần phiên thật như hồ sơ, thành viên, lời mời và dữ liệu quản trị. Chưa đối chiếu toàn bộ mức 100%, 125%, 150%.

Các bảng trên ghi nhận hiện tượng trước khi sửa. Đã sửa phần trình bày, giữ nguyên quyền, mã trạng thái và API. Đã chạy riêng vi-VN và en-US trên 13 màn hình WinForms với dữ liệu mẫu. Đã kiểm tra nhãn, danh sách trạng thái, ngày trên lịch, công thức tương tác, hướng dẫn giao việc và khoảng cách giữa các nút. Chưa thấy lỗi mới trong những trạng thái đã xem.

Đã bổ sung 10 ca kiểm thử song ngữ trong LocalizedScreenTests.cs và LanguageResourcesTests.cs. Build thành công với 6 cảnh báo có sẵn. Cả 270 ca được chọn đều đạt, gồm 175 ca ứng dụng, 92 ca API và 3 ca lưu bản kịch bản trên PostgreSQL. Đã xác minh cụm thử riêng scrum83_test_77facf491b và cơ sở dữ liệu scrum83_test trước khi áp dụng schema và migration. Đã dừng và dọn cụm sau thử nghiệm.

## Kiểm tra phiên đăng nhập và DPI ngày 24/12/2026 — đã sửa các lỗi ghi nhận ban đầu

Đã xác minh cụm PostgreSQL riêng scrum83_dpi_834ac61 trên 127.0.0.1 cổng 55468, database scrum83_dpi_test có 0 bảng trước khi nạp schema, seed và migration. Đăng nhập bằng AuthApiFacade.LoginAsync qua API thử cổng 55469 với tài khoản chủ dự án và quản trị hệ thống. Đã gọi AccessAsync và áp dụng ProjectContext cho dự án có 3 thành viên. Không gửi thư, đổi quyền, đổi mật khẩu hay lưu thay đổi hồ sơ. API trả 404 khi tài khoản mẫu chưa có ảnh, giao diện dùng chữ viết tắt.

Đã đo 8 màn hình × 2 ngôn ngữ × 3 tỷ lệ. Mở riêng các Form và UserControl đã build trong chương trình kiểm tra WinForms. Không đi qua toàn bộ luồng đăng nhập và điều hướng của BoardForm. 125% là DPI thật (120). Hai mức còn lại dùng Control.Scale từ 120 DPI và ước lượng kích thước chữ theo tỷ lệ. DeviceDpi và các phép đo tự vẽ vẫn dùng 120 DPI. Không dùng kết quả mô phỏng để kết luận về Windows ở DPI khác. Khi hộp thoại thành viên tải xong, công cụ xem cửa sổ hết hạn. Đã kiểm tra nội dung ba hàng bằng điều khiển WinForms và mã nguồn.

### Lỗi bố cục ảnh hưởng thao tác ở cả hai ngôn ngữ

| Tỷ lệ | Vùng thử (px) | Đáy nút đăng xuất (px) | Đầu bảng người dùng và báo cáo (px) | Đáy đầu trang (px) |
|---|---|---|---|---|
| 100% mô phỏng | 1056 × 672 | 1046 | 26 | 150 |
| 125% thật | 1320 × 840 | 893 | 32 | 188 |
| 150% mô phỏng | 1584 × 1008 | 1136 | 38 | 226 |

1. **Quản trị người dùng và Báo cáo vi phạm.** Ở 125%, bảng có bốn người nhưng chỉ thấy dòng cuối. Báo cáo có một dòng nhưng nhìn trống, mất cả tên cột. AdminUserManagementControl.cs và AdminReportsControl.cs dòng 50–52 thêm vùng Dock Fill sau thanh phân trang và phần đầu. Bảng nằm dưới phần đầu 156 px. Sửa thứ tự Dock, kiểm tra bảng không giao với đầu và chân trang khi có 0, 1, 4 dòng.
2. **Hồ sơ.** Ở 125%, đáy các nút Hủy, Lưu và Đăng xuất vượt vùng hiển thị 53 px. ProfileControl.Designer.cs:37,297–331 tắt cuộn và lấy chiều cao tối thiểu theo nội dung cả khi xếp dọc. BoardForm.cs:1166 gắn màn hình theo Dock Fill. Đề xuất cho phép cuộn tới mọi nút khi thiếu chiều cao, kiểm tra lại chuyển giữa một và hai cột, cả khi dùng bàn phím.
3. **Bốn màn hình quản trị.** Mô tả ngay dưới tiêu đề bị che một phần. Các hàm BuildHeader đặt tiêu đề tại y=12, mô tả tại y=52 trong khi tiêu đề đo được cao 52 px. Thống kê còn cắt dòng thứ hai ở thẻ người dùng và dự án. AdminStatisticsControl.cs:143–155 dành 38 px cho số, vùng mô tả chỉ còn 28 px. Đo chiều cao theo chữ sau dịch và tính lại vị trí khi đổi kích thước.

### Ngôn ngữ và ngày tháng

- **Thành viên.** Bản Anh vẫn có “Tham gia 24/12/2026”. ProjectMembersDialog.cs:298,315–318 cố định nội dung ngày và các mã OWNER, MANAGER, CREATOR. Dùng tài nguyên và nhãn vai trò tách khỏi giá trị gửi API.
- **Mời thành viên và Lời mời của tôi.** Bản Việt còn Creator. Bản Anh dùng cột “Expired” cho ngày hết hạn kể cả khi đang chờ, ngày vẫn là 25/12/2026. Xem InviteMemberDialog.cs:384,429–439, MyInvitationsDialog.cs:253–256,288–291 và hai Designer dòng 199,180. Dùng nhãn “Expires”, dịch vai trò và dùng định dạng ngày theo ngôn ngữ.
- **Người dùng, báo cáo, gói dịch vụ.** Bản Anh còn “Trang 1/1” và ngày theo dd/MM/yyyy. Bản Việt còn System Admin, PROJECT và mã lọc như ACTIVE, IN_REVIEW, CANCELLED. Xem AdminUserManagementControl.cs:75,105,335,398–399, AdminReportsControl.cs:73,103,326,388, AdminPlansControl.cs:117,420–425,450. Tách nhãn khỏi mã lọc và dùng tài nguyên cho phân trang.
- **Thống kê.** Bản Việt còn Project, Content, ACTIVE, Active/Locked/Disabled. Cả hai bản hiện SCRIPT và IN_REVIEW. AdminStatisticsControl.cs:67,161,314–340 hiển thị trực tiếp chuỗi và khóa thống kê. Dịch nhãn trong thẻ và bảng, giữ nguyên mã nhóm và số lượng.

### Kiểm tra lại sau sửa

Đã thêm 10 ca trong LocalizedScreenTests. Build thành công, 6 cảnh báo có sẵn. Đạt 185 ca ứng dụng, 526 ca API ngoài nhóm Database và 3 ca lưu kịch bản PostgreSQL, không bỏ qua ca nào trong phạm vi chọn. Đã xác minh cụm thử mới scrum83_dpi_c186af5, cổng 55478, database scrum83_dpi_test rỗng trước migration. Đã dừng API và dọn cụm sau khi kiểm tra.

Đã chạy lại 48 tổ hợp bằng các cửa sổ WinForms riêng với phiên đăng nhập qua API. Xem trực tiếp 8 màn hình ở cả hai ngôn ngữ tại 125%, gồm danh sách 3 thành viên đã nạp. Đã cuộn thủ công đến Hủy, Lưu và Đăng xuất. Hai bảng quản trị hiển thị đủ 4 người và 1 báo cáo. Thẻ thống kê hiển thị đủ phần mô tả với dữ liệu thử. Định dạng ngày, nhãn vai trò và trạng thái thay đổi theo ngôn ngữ. Không thực hiện thay đổi quyền hay gửi lời mời.

| Tỷ lệ | Đáy nút đăng xuất sau cuộn / chiều cao vùng (px) | Đầu bảng người dùng và báo cáo / đáy đầu trang (px) |
|---|---|---|
| 100% mô phỏng | 637 / 672 | 145 / 135 |
| 125% thật | 805 / 840 | 195 / 183 |
| 150% mô phỏng | 926 / 1008 | 161 / 147 |

Các số đo giống nhau ở hai ngôn ngữ. Phép mô phỏng không thay đổi DPI hệ thống. Ở 150% phép ước lượng báo rủi ro về chiều rộng nhãn phân trang, nhãn ngôn ngữ và nút đổi mật khẩu tiếng Anh. Cần DPI thật để kết luận vì các điều khiển tự đo vẫn dùng 120 DPI.

### Kiểm tra lại nút gỡ thành viên và phân trang gói dịch vụ — đã sửa

Đã đo chiều rộng nút theo nhãn dịch và dùng cùng giá trị cho cột. Phân trang được sắp xếp lại khi kích thước nhãn thay đổi. Bốn ca hồi quy mới kiểm tra hai ngôn ngữ, quyền của chủ dự án cuối cùng, lần tải đầu, thay đổi số trang và kích thước cửa sổ. Bản build có 6 cảnh báo, 0 lỗi. Đạt 189 ca ứng dụng, 526 ca API và 3 ca PostgreSQL.

Đã kiểm tra lại cả 48 tổ hợp với tài khoản thử qua API, gồm 8 màn hình, 2 ngôn ngữ và 3 tỷ lệ. Ở 125% thật, cả ba hàng thành viên hiện đủ nhãn, nút của chủ dự án cuối cùng vẫn bị khóa. Cả hai bản hiện đúng nhãn phân trang ngay sau khi tải một đăng ký. Đã cuộn được tới các nút cuối trang hồ sơ ở cả hai bản.

| Tỷ lệ | Rộng chữ / nút Gỡ (px) | Rộng chữ / nút Remove (px) | Khoảng cách nhãn tới nút trước / giữa hai nút (px) |
|---|---|---|---|
| 100% mô phỏng | 18 / 48 | 50 / 70 | 12 / 8 |
| 125% thật | 22 / 60 | 63 / 88 | 12 / 8 |
| 150% mô phỏng | 26 / 72 | 76 / 106 | 12 / 8 |

Khoảng cách đo theo khung điều khiển. Cảnh báo ước lượng ở 150% vẫn cần đối chiếu trên màn hình 144 DPI vì nhãn tự giãn theo DPI thật. Ví dụ, chữ phân trang gói ước tính rộng 150 px trong khung 136 px ở bản Việt, 143 px trong khung 130 px ở bản Anh. Nút đổi mật khẩu tiếng Anh ước tính 284 px trong khung 282 px. Chưa xác nhận cắt chữ thực tế tại 150%.

#### Hiện tượng và nguyên nhân trước khi sửa

1. **Thành viên dự án, tiếng Anh.** Sau khi tải ba thành viên ở 125%, cả ba nút Remove chỉ hiện “Remov”. ProjectMembersDialog.cs:251,341–342 cố định cả cột và nút ở S(48). Chiều rộng chữ chưa có đệm là 63 px, nút chỉ rộng 60 px. Hai mức mô phỏng lần lượt cho kết quả 50/48 và 76/72 px. Đề xuất đo theo font và nhãn đã dịch, cộng đệm, cho cột và nút dùng chung kích thước. Kiểm tra phần tên, email, vai trò không bị thu hẹp quá mức, giữ khóa thao tác với chủ dự án cuối cùng.
2. **Gói dịch vụ, cả hai ngôn ngữ.** Mở màn hình với một đăng ký ở 1320 × 840, nhãn Trang 1/1 hoặc Page 1/1 chồng lên nút trước và một phần nút sau. Phóng to cửa sổ tiếng Anh thì hết chồng. AdminPlansControl.cs:253–256,285–290,453 đặt vị trí nhãn tự giãn theo sự kiện Resize của đầu bảng, trong khi RenderPager đổi chữ sau khi dữ liệu về. Đề xuất bố trí lại khi nhãn đổi kích thước hoặc dùng hàng tự sắp xếp. Test ngay lần nạp đầu, chuyển trang và thay đổi kích thước với tổng số dài. Đảm bảo không che tiêu đề và không đổi logic phân trang.

## PR #58 — Kiểm thử giao diện dự án sau khi ghép develop

[CI lần 42](https://github.com/Piu-Empire/CreatorFlow/actions/runs/51630198355/job/159587313353) tại commit b8e459b đã build Release và chạy thành công test API. Trong 537 ca phía ứng dụng, 523 đạt và 14 lỗi đều ở `tests/CreatorFlow.IntegrationTests/ApiClients/ProjectShellTests.cs`. Nhóm 189 ca chạy riêng trước khi push chưa bao gồm lớp này.

### Tái hiện

Trên Windows, build Release rồi chạy lệnh của CI từ thư mục gốc.

```powershell
dotnet test tests/CreatorFlow.IntegrationTests --configuration Release --no-build --no-restore --filter "FullyQualifiedName!~CreatorFlow.IntegrationTests.Database&TestCategory!=ApiLive"
```

### Nguyên nhân và bằng chứng

Hàm RunSta ở dòng 741 tạo luồng STA mà không thiết lập văn hóa. Ui.T chọn tài nguyên theo CurrentUICulture. Các phép so sánh cố định bằng tiếng Việt phụ thuộc ngôn ngữ máy và một số nhãn cũ vẫn còn từ “Project”.

- Sáu ca chọn dự án tại các dòng 53, 73, 94 và 113 tìm nhãn nhóm hoặc thông báo tiếng Việt. CI trả về “Could not load projects” và “Showing previous results”.
- Dòng 155 chờ “Thêm Project” trong khi CI hiển thị “Add project” và bản Việt hiện dùng “Thêm dự án”.
- Ba ca phân quyền tại dòng 209 đếm nhãn “Chưa khả dụng” trong khi ProjectSettingsControl dùng Ui.T("Unavailable").
- Dòng 303 kiểm tra thông báo xác minh lại theo tiếng Việt, CI trả về “Confirm again to continue”.
- Dòng 495 và 518 so sánh tiêu đề công việc, CI trả về “Could not load tasks” và “Project changed”.
- Dòng 545 tìm nút lời mời bằng tên tiếng Việt.

### Đề xuất và rủi ro

Chạy các tình huống trên với vi-VN và en-US riêng trên từng luồng STA. Dùng kỳ vọng độc lập theo ngôn ngữ, giữ kiểm tra hiển thị, quyền, tải lại và số lần gửi yêu cầu. Không ép toàn bộ CI dùng tiếng Việt vì có thể bỏ sót lỗi dịch. Các phép so sánh thất bại sớm có thể che lỗi ở các bước sau. Chạy lại toàn bộ nhóm Release của CI trước khi cập nhật PR.

### Kết quả kiểm tra lại

Đã tái hiện đủ 14 lỗi trên máy trước khi sửa. Sau khi tách ngôn ngữ trên từng luồng STA, 15 tình huống chạy ở cả hai ngôn ngữ, gồm cả trường hợp danh sách trống. Build Release thành công. Cả 552 test ứng dụng và 526 test API trong phạm vi CI đều đạt. Ngoài phạm vi CI, 77 test API dùng PostgreSQL và 4 test ứng dụng dùng PostgreSQL hoặc API cục bộ cũng đạt. Không có ca bị bỏ qua.
