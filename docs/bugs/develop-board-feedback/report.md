# Phản hồi Bảng sản xuất và Cài đặt dự án

Đối chiếu ảnh và mã tại bản origin/develop lưu trên máy, aca1dcf. Workspace đang ở SCRUM-61, HEAD 567f0d1, develop cục bộ ở b227de3. Chưa xác nhận phiên bản chạy trong ảnh, chưa tái hiện runtime. Đường dẫn bên dưới tính từ src/CreatorFlow trừ khi ghi rõ API.

## 1. Mở Quản lý dự án nhưng Bảng sản xuất vẫn sáng

Từ Bảng sản xuất, mở bộ chọn dự án → Quản lý dự án. Ảnh 1–2 cho thấy đường dẫn đúng, thanh bên và tên cửa sổ sai.

Forms/Board/BoardForm.Projects.cs dòng 137, 162–177 mở trang cài đặt. ShowProjectPage dòng 63–91 cập nhật đầu trang nhưng thiếu chọn mục tương ứng. Controls/SidebarControl.cs dòng 189, 503–506 dùng khóa Project Settings. BoardForm.Designer.cs dòng 131 đặt tiêu đề cố định bằng tiếng Anh.

Đề xuất đồng bộ mục đang chọn và tiêu đề theo trang thực sự mở từ cả bộ chọn lẫn thanh bên. Kiểm tra lúc quay về bảng, hủy chuyển trang và đổi dự án để tránh tô sáng sai. Dùng khóa điều hướng độc lập với bản dịch.

## 2. Tạo xong vẫn thấy danh sách cũ

Mở Kho nội dung → Tạo nội dung trên thanh trên cùng → lưu thành công. BoardForm.cs dòng 196 và 769–778 chỉ gọi ReloadBoard. BoardForm.ContentLibrary.cs dòng 87–106 có truy vấn riêng, dòng 204–218 làm mới sau khi sửa chi tiết. Luồng tạo thiếu cập nhật trang kho.

Đề xuất chạy lại truy vấn hiện tại khi tạo thành công nếu kho vẫn mở. Nút Làm mới dùng cùng hành vi. Giữ bộ lọc, sắp xếp và dự án. Mục mới có thể nằm ngoài bộ lọc hoặc ở cuối danh sách. Bỏ kết quả cũ khi người dùng đổi trang hoặc dự án. Nếu tải lại lỗi, nói rõ đã tạo thành công để tránh tạo trùng.

## 3. Kiểm duyệt

- Ảnh 6–7. Trên thẻ REVIEW, BoardForm.cs dòng 596–615 mở ReviewDecisionDialog khi bấm trái. Dòng 671–675 chọn thẻ và mở chi tiết khi bấm phải trong chế độ API. Đây là hai nhánh xử lý khác nhau. Đề xuất cả hai mở cùng hộp kiểm duyệt với người có quyền, bấm thân thẻ để xem chi tiết. Giữ kiểm tra quyền tại Service, chỉ thay trạng thái khi xác nhận, bắt buộc lý do khi từ chối. Hủy không tạo quyết định. Tránh gửi trùng khi bấm liên tiếp.
- Ảnh 6 cho thấy tiêu đề dài bị cắt. ReviewDecisionDialog.cs dòng 33–50 đặt khung 580 × 356, tiêu đề cao 38 và dòng thông tin bắt đầu ở vị trí 62. Dòng 99–121 đặt hàng nút cố định. Khung không co theo chữ. Ảnh kết thúc ngay ở hàng nút nên chưa đủ chứng cứ kết luận nút bị cắt trong ứng dụng. Đề xuất tính chiều cao theo chữ, cho xem đủ tiêu đề và giữ hàng nút trong vùng nhìn thấy. Xác minh lại ở nhiều DPI và hai ngôn ngữ.

## 4. Sửa kịch bản khi đã sản xuất

Trong src/CreatorFlow.Api/Services/ContentDetail/ContentDetailService.cs dòng 216–247 và 400–418, quyền lưu xét vai trò và phân công, chỉ khóa theo trạng thái Published và Archived. Vì vậy người đủ quyền vẫn có thể sửa ở Production. Chưa có căn cứ coi chuyển SCRIPT → PRODUCTION là một lần phê duyệt riêng.

Đề xuất khóa từ PRODUCTION trở đi, kể cả EDITING sau từ chối, nếu nhóm chấp nhận việc chỉ sửa bản dựng ở vòng đó. Giữ quyền hiện có trước mốc khóa. Service phải chặn cả yêu cầu từ cửa sổ cũ khi trạng thái vừa đổi. UI cho đọc, giải thích lý do và chặn lưu hoặc chèn từ AI. Rủi ro là không sửa được lời thoại theo phản hồi. Nếu cần sửa lời thoại, phương án khác là giữ bản gốc tại thời điểm chuyển sang sản xuất và cho sửa bản làm việc, cần duyệt riêng phạm vi lưu phiên bản.

## 5. Giải thích các ô và tab

- Ảnh 5. Controls/ScriptEditorControl.cs dòng 178–188, 523, 570 dùng ô dưới để nhận và chỉnh gợi ý AI trước khi chèn. Thiếu nhãn mô tả. Xem câu chữ trong [yêu cầu ngôn ngữ](../../tasks/app-language/requirements.md).
- Ảnh 8. Controls/ProjectSettingsControl.cs dòng 123–143 đánh dấu Vai trò & quyền, Nền tảng và Tags là chưa khả dụng, không gắn thao tác mở. Đây là chức năng chưa triển khai. Đổi vai trò qua Thành viên nếu đủ quyền.
- Ảnh 9. Controls/ContentDetailPanel.cs dòng 1136, 1268–1282 nhận bốn số nhập tay rồi gọi RecordMetric. API Services/Metrics/MetricRules.cs dòng 11–15 cho Chủ dự án hoặc Quản lý ghi khi nền tảng hoặc nội dung đã xuất bản. UX dòng 679 chỉ nêu nội dung đã xuất bản. PLANNED trên một nền tảng chưa đủ để kết luận quyền ghi. Cần xác minh trạng thái nội dung và kết quả lưu nếu điều tra riêng. Chưa thay đổi quy tắc này. Đồng bộ tự động để sau.
