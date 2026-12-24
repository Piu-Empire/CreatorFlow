# CreatorFlow • Ngôn ngữ giao diện

**Trạng thái** Chờ duyệt yêu cầu. Phạm vi là toàn bộ ứng dụng WinForms.

## Mục tiêu

Người dùng chọn Tiếng Việt hoặc English một lần và hoàn thành mọi thao tác bằng ngôn ngữ đó. Ví dụ khi mở Cài đặt dự án, tiêu đề cửa sổ, thanh bên, đường dẫn và nội dung trang đều phải khớp nhau. Ảnh 1–9 là các trường hợp nghiệm thu tiêu biểu.

## Trải nghiệm đề xuất và giả định

- Mặc định Tiếng Việt. Trên màn hình đăng nhập, đặt bộ chọn gọn ở góc trên bên phải. Trong ứng dụng, bấm ảnh đại diện → Tài khoản → Ngôn ngữ giao diện. Giữ luồng mở thẳng Tài khoản theo UX. Đây là tùy chọn cá nhân, độc lập với dự án và vai trò.
- Dùng hộp chọn chung, nhãn luôn hiện, hai lựa chọn giữ nguyên tên bản ngữ. Dấu chọn thể hiện lựa chọn hiện tại. Hỗ trợ bàn phím. Dùng Segoe UI, màu, khoảng cách và trạng thái focus theo UI Style Guide.
- Chọn ngôn ngữ áp dụng ngay, không đăng xuất. Giữ màn hình, dự án, bộ lọc, thẻ đang chọn, dữ liệu nhập dở và trạng thái chưa lưu. Nếu hộp thoại đang chặn thao tác, đóng hộp thoại theo cách bình thường rồi mới đổi ngôn ngữ. Không tự đóng hoặc tự lưu.
- Nhớ lựa chọn theo người dùng Windows trên máy này, kể cả sau đăng xuất. Các tài khoản CreatorFlow dùng chung phiên Windows sẽ dùng chung lựa chọn. Chưa đồng bộ qua máy khác. Nếu không đọc được tùy chọn, dùng tiếng Việt. Nếu ghi thất bại, thông báo lựa chọn chỉ có hiệu lực trong phiên này.

## Phạm vi bản dịch

Bao gồm khởi động, xác thực và khôi phục mật khẩu, chọn/tạo dự án, khung ứng dụng, tài khoản, thông báo, quản trị, cài đặt, thành viên, lời mời, tổng quan, bảng sản xuất, kho nội dung, ngân hàng ý tưởng, lịch, công việc, kiểm duyệt, báo cáo, trợ lý AI và mọi hộp thoại, bảng chi tiết liên quan.

Áp dụng cả với chữ vẽ trực tiếp, tiêu đề cửa sổ, gợi ý nhập, chú giải, nhãn trợ năng, bộ lọc, thông báo tạm, trạng thái rỗng, lỗi nhập liệu, lỗi dịch vụ và thông báo hệ thống do ứng dụng tạo. Thông báo đến muộn dùng ngôn ngữ hiện tại. Lỗi đã biết dùng mã lỗi để chọn câu dịch. Lỗi lạ có câu chung an toàn bằng ngôn ngữ đang chọn. Không hiện ngoại lệ thô.

### Mẫu dùng để duyệt câu chữ

| Vị trí | Tiếng Việt | English |
|---|---|---|
| Tài khoản | Ngôn ngữ giao diện | Display language |
| Cửa sổ | CreatorFlow — Cài đặt dự án | CreatorFlow — Project settings |
| Điều hướng | Bảng sản xuất · Kho nội dung · Ngân hàng ý tưởng | Production board · Content library · Idea bank |
| Dự án | Thêm dự án · Vai trò và quyền · Nền tảng · Thẻ | Add project · Roles and permissions · Platforms · Tags |
| Vai trò | Chủ dự án · Quản lý · Người sáng tạo | Owner · Manager · Creator |
| Loại và phân công | Video ngắn · Người phụ trách | Short video · Assignee |
| Quy trình | Ý tưởng → Kịch bản → Sản xuất → Hậu kỳ → Kiểm duyệt → Sẵn sàng → Đã xuất bản | Idea → Script → Production → Editing → Review → Ready → Published |
| Kiểm duyệt | Phê duyệt · Từ chối · Đóng | Approve · Reject · Close |
| Phản hồi | Hãy nhập lý do từ chối. | Enter a reason for rejecting this content. |
| Kịch bản | Bản nháp do AI gợi ý | AI-generated draft |
| Gợi ý trong ô | Chọn Gợi ý để tạo bản nháp. Bạn có thể sửa trước khi chèn. | Select Suggest to generate a draft. You can edit it before inserting it. |
| Số liệu | Đã lên kế hoạch · Lượt xem · Lượt thích · Bình luận · Lượt chia sẻ | Planned · Views · Likes · Comments · Shares |
| Ví dụ ngày và số | 31/12/2026 · 1.250 lượt xem | Dec 31, 2026 · 1,250 views |

### Ranh giới dữ liệu

- Dùng mã ổn định cho điều hướng, trạng thái, quyền và lựa chọn. Chỉ dịch nhãn. Tách câu hoàn chỉnh theo ngữ cảnh, hỗ trợ biến, số ít và số nhiều. Dùng định dạng vi-VN và en-US cho hiển thị và nhập liệu, giữ nguyên giá trị, múi giờ và định dạng trao đổi với API.
- Giữ nguyên CreatorFlow, tên nền tảng, mã CNT, tên riêng, dữ liệu do người dùng nhập, phản hồi, kịch bản và kết quả AI. Không tự dịch lịch sử dạng văn bản tự do. Không thay đổi ngôn ngữ sinh nội dung AI, email hay giao diện hệ điều hành.
- Khi thiếu bản dịch, dùng bản tiếng Việt dự phòng và ghi nhận khóa thiếu để sửa. Đây là tình huống lỗi. Bản nghiệm thu cần đủ cả hai bộ câu, không lộ khóa hay mã như SHORT_VIDEO.

## Tiêu chí hoàn thành

1. Từ lần mở đầu, đổi Việt → Anh ở đăng nhập, đăng nhập, chọn dự án, đổi Anh → Việt tại Tài khoản và mở lại ứng dụng. Từng bước hiển thị đúng lựa chọn mới nhất.
2. Đối chiếu hai ngôn ngữ trên toàn bộ nhóm màn hình ở trên, gồm tài khoản quản trị và ba vai trò dự án. Không ghép nhãn song ngữ kiểu “Approve (Phê duyệt)”, không còn thông báo tiếng Việt thiếu dấu do ứng dụng tạo.
3. Đổi ngôn ngữ khi có dữ liệu nhập dở ở nơi cho phép chuyển, kiểm tra cả hủy điều hướng. Không mất dữ liệu, phát sinh lệnh lưu, đổi dự án hay thay quyền. Ngày 03/04 theo định dạng Việt vẫn là ngày 3 tháng 4 ở bản Anh.
4. Kiểm tra nhãn dài, lỗi, bảng, thanh bên, hộp kiểm duyệt và vùng chi tiết ở DPI 100%, 125%, 150%. Không che nút, cắt chữ quan trọng hoặc chồng hàng. Tiêu đề rút gọn phải xem được đầy đủ.

## Góp ý độc lập cần duyệt riêng

- Đặt nút **Mở ngân hàng ý tưởng / Open idea bank** ở cột Ý tưởng trên bảng, giữ nguyên dự án. Tránh làm mất bản nháp trong hộp tạo nội dung. Giữ nút + như hiện tại.
- Thêm **Làm mới / Refresh** ở Kho nội dung và nhãn cùng gợi ý cho ô bản nháp AI như bảng trên. Gợi ý biến mất khi nhập và không được chèn vào kịch bản.
- Các lỗi và lựa chọn về kiểm duyệt, khóa kịch bản được ghi trong [báo cáo riêng](../../bugs/develop-board-feedback/report.md). Mở chức năng cho ba tab đang tắt và tự lấy số liệu qua API nền tảng nằm ngoài đợt dịch.
