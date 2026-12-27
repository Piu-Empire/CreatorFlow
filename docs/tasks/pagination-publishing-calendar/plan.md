# Kế hoạch phân trang và lịch xuất bản

Đã duyệt [yêu cầu](requirements.md) và hướng sửa trong [báo cáo lỗi](bug-report.md), gồm 10 mục/trang, hạn từ hôm nay đến hết hai ngày tới và ngoại lệ đăng sớm. Kế hoạch này đang chờ duyệt.

Phạm vi bên dưới tính từ src. Bỏ qua bản sao CreatorFlow/CreatorFlow đã bị loại khỏi build. Giữ kiến trúc và quyền theo Project, dùng tài nguyên Việt/Anh trong CreatorFlow/Resources và mẫu giao diện chung. Không thêm package, đổi schema, cập nhật hàng loạt bài cũ hoặc tự đăng lên nền tảng.

## 1. Phân trang hai bảng

- Trong CreatorFlow/Controls/ContentLibrary/ContentLibraryControl.cs và IdeaBank/IdeaBankControl.cs, giữ danh sách đầy đủ cho tìm kiếm, lọc, sắp xếp và tra cứu ID. Chỉ truyền tối đa 10 mục của trang hiện tại cho phần vẽ hàng. Dùng chung thanh phân trang ở chân hai bảng, giữ khoảng mục và tổng sau lọc, số trang, Trước/Tiếp. Hiện cả khi chỉ có một trang.
- Đổi điều kiện hoặc Project về trang đầu, tải lại giữ trang hợp lệ, xóa hết trang cuối thì lùi trang. Đặt lại cuộn khi chuyển trang. Khi có yêu cầu mở theo ID, chọn đúng trang chứa mục đó.
- **Kiểm chứng** với 0, 1, 10, 11 và 21 mục. Kiểm tra nút biên, thứ tự xuyên trang, lọc từ trang cuối, xóa, mở chi tiết và chuyển ý tưởng đúng ID.

## 2. Hiển thị đúng lý do khóa lịch

- Trong CreatorFlow.Api/Services/ContentDetail/ContentDetailService.cs và CreatorFlow/Services/ContentService.cs, phân biệt đổi hoặc bỏ ngày đăng của bài đã xuất bản bằng cách so với giá trị đã lưu. Giữ kiểm tra quyền và khóa chỉnh sửa.
- Truyền mã lỗi cụ thể qua ApiClients/ApiClient.Tasks.cs, Services/Backends/ApiTaskCall.cs và đường lưu của Controls/ContentDetailPanel.cs. Ánh xạ sang chuỗi bản địa hóa trước khi lỗi bị chuyển thành InvalidInput. Không dựa vào nội dung chuỗi lỗi của máy chủ.
- **Kiểm chứng** thêm, đổi và bỏ ngày đều báo “Nội dung đã xuất bản nên không thể thay đổi lịch đăng.” Kiểm tra sửa riêng tiêu đề, dữ liệu sai, thiếu quyền và lỗi mạng không bị gán nhầm thông báo. Không ghi thay đổi khi bị khóa.

## 3. Bảo đảm điều kiện xuất bản và lưu nguyên tử

- Bổ sung cờ xác nhận tùy chọn mặc định tắt trong CreatorFlow.Contracts/Workflow/WorkflowRequests.cs. Đọc ngày dự kiến đã lưu qua CreatorFlow.Api/Models/Workflow và Repositories/Workflow. Trong Services/Workflow/WorkflowService.cs của API, kiểm tra thành viên, bước chuyển hợp lệ và yêu cầu xác nhận khi READY → PUBLISHED thiếu ngày. Client không được tự chỉ định ngày qua cờ này.
- Trong WorkflowRepository.cs và IWorkflowRepository.cs, dùng transaction hiện có để cập nhật có điều kiện theo trạng thái và ngày đã đọc, rồi ghi lịch sử. Chỉ điền hôm nay khi đã xác nhận và ngày còn trống. Dùng quy ước ngày của ứng dụng, kiểm tra chuyển đổi UTC khi lưu và đọc. Nếu trạng thái hoặc lịch đã đổi đồng thời, trả xung đột để tải lại. Không thay deadline, không nới kiểm tra nhập ngày thủ công.
- Đồng bộ quy tắc cho CreatorFlow/Services/WorkflowService.cs, Repositories/Interfaces/IContentRepository.cs và Repositories/InMemory/InMemoryContentRepository.cs trong luồng cục bộ. Cập nhật các bản giả lập trong test bị ảnh hưởng.
- **Kiểm chứng** gọi trực tiếp Service/API thiếu xác nhận phải bị chặn khi thiếu ngày. Có lịch thì giữ nguyên. Xác nhận đăng sớm được phép dù deadline ở tương lai. Kiểm tra thiếu quyền, nhảy bước, gửi lặp, thay đổi đồng thời, lỗi ghi lịch sử phải rollback và ngày hiển thị đúng ở ranh giới ngày.

## 4. Xác nhận ở Bảng sản xuất và Chi tiết nội dung

- Dùng cùng hộp thoại cho CreatorFlow/Forms/Board/BoardForm.cs và Controls/ContentDetailPanel.cs. Dựa vào ngày đã lưu, không lấy ngày mặc định của ô chưa tích. Truyền lựa chọn qua Services/Backends/IContentDetailBackend.cs, ApiContentDetailBackend.cs hoặc WorkflowService cục bộ. Giữ xử lý thay đổi chưa lưu hiện có.
- Khi thiếu ngày, hỏi “Bạn đã đăng nội dung này chưa?”. Chọn “Chưa”, Esc hoặc đóng thì hủy. Chọn “Đã đăng” thì gửi một yêu cầu chuyển bước. Khi thành công tải lại dữ liệu liên quan để bảng, chi tiết và lịch đồng nhất. Khi xung đột yêu cầu tải lại, không tự xác nhận.
- **Kiểm chứng** cả hai điểm thao tác, có và thiếu lịch, từng cách đóng hộp thoại, quyền hợp lệ và bị từ chối. Hủy không ghi ngày, trạng thái hoặc lịch sử. Thành công chỉ thêm một dòng lịch sử.

## 5. Tách hai nhóm dưới lịch và kiểm tra nhắc hạn

- Trong CreatorFlow/Controls/CalendarDateLogic.cs và CalendarControl.cs, dùng cùng tập thẻ đã lọc theo Project. Loại Published và Archived khỏi hai nhóm. Chưa xếp lịch chỉ xét thiếu PlannedPublishAt. Sắp đến hạn xét deadline từ hôm nay đến hôm nay + 2 ngày, xếp gần nhất trước. Mỗi ID xuất hiện tối đa một lần mỗi nhóm. Giữ các mốc trên lưới và cập nhật bộ đếm, trạng thái rỗng.
- Trong CalendarGridView.cs, bố trí hai hàng có số lượng, hiện hạn trên thẻ sắp đến hạn. Mỗi nhóm có vị trí cuộn, thanh kéo dọc và xử lý bánh xe riêng. Tính lại vùng bấm sau cuộn hoặc đổi kích thước, đặt lại khi đổi bộ lọc. Giữ luồng xem nhanh và mở chi tiết.
- Đối chiếu CreatorFlow.Api/Services/Notifications/NotificationService.cs và Repositories/Notifications/NotificationRepository.cs. Truy vấn nhắc hạn đã loại bài hoàn tất. Chỉ sửa nơi còn tạo nhắc đăng hoặc nhắc hạn cho bài đã xuất bản nếu xác nhận có đường phát sinh đó. Giữ thông báo cũ và thông báo khác.
- **Kiểm chứng** thử hạn hôm qua, hôm nay, +2, +3, thiếu hạn và thiếu lịch ở từng trạng thái. Đối chiếu cùng ID giữa chi tiết và lịch sau tải lại, nhất là trường hợp CNT-002. Thử tháng/tuần/ngày, bộ lọc, danh sách dài, cửa sổ hẹp, cuộn tới thẻ cuối và mở đúng mục. Kiểm tra sau xuất bản không sinh nhắc mới.

## 6. Kiểm tra sau triển khai

- Bổ sung ca tự động phù hợp trong tests/CreatorFlow.Api.Tests (Workflow, ContentDetail, Notifications) và tests/CreatorFlow.IntegrationTests (Shared, ApiClients). Kiểm tra tĩnh các điểm gọi, tài nguyên Việt/Anh và phạm vi diff.
- Theo post-change-test-workflow, trình kịch bản, kết quả mong đợi và rủi ro để xin duyệt trước khi build, chạy test hoặc mở ứng dụng. Sau khi được phép, build CreatorFlow.slnx, chạy các nhóm liên quan và kiểm tra giao diện theo từng bước trên. Xác nhận riêng môi trường và quyền trước thao tác API/database có ghi dữ liệu.
- Ghi kết quả thực tế, tách phần chưa kiểm chứng. Nếu gặp lỗi, hoàn tất các kiểm tra độc lập còn khả thi và lập báo cáo trước khi sửa.
