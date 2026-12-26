# Mở chi tiết từ lịch làm mất màn hình lịch khi dùng API

## Tái hiện và tác động

Ngày 26/12/2026, WinForms DayCheck, Owner trên creatorflow_dev. Mở Lịch xuất bản → Ngày → chọn CNT-002 ở Chưa xếp lịch. Chi tiết mở đúng CNT-002 nhưng nền chuyển thành Bảng sản xuất. Đóng chi tiết vẫn ở Board. Vào lại lịch thấy chế độ Tháng. Người dùng mất ngày, chế độ xem và vị trí cuộn. Không thấy mất dữ liệu. Trong --demo, cùng thao tác giữ lịch bên cạnh chi tiết.

## Nguyên nhân

Trong src/CreatorFlow/Forms/Board, BoardForm.cs đăng ký ContentOpened với OpenContentById (1390). Nhánh có backend gọi OpenGlobalContentAsync (1058–1062). BoardForm.GlobalSearch.cs (95–116) kiểm tra phiên, dự án và tải thẻ rồi gọi OpenContentLibraryDetail. BoardForm.ContentLibrary.cs (181–199) chỉ giữ trang khi đang ở ContentLibraryControl. Với lịch, nhánh này gọi CloseCalendar, hủy control và chuyển về Board.

## Phương án đã duyệt

Giữ lịch khi sự kiện mở chi tiết bắt nguồn từ chính lịch. Giữ kiểm tra quyền, phiên, dự án, thay đổi chưa lưu và bỏ qua phản hồi trễ khi người dùng đã rời lịch. Không đổi điều hướng từ tìm kiếm toàn cục hay Kho nội dung. Rủi ro chính là hiển thị dữ liệu cũ sau khi lưu hoặc mở sai dự án khi tải chậm. Kiểm tra lại từ các mốc ngày, hai nhóm dưới lịch, sau khi lọc, chỉnh sửa, đóng chi tiết và chuyển dự án.

## Trạng thái triển khai

Đã sửa mã nguồn. Trước đây LoadServerBoardAsync yêu cầu _calendar phải null nên bỏ cả phản hồi cho lịch đang mở. Hiện phản hồi phải thuộc đúng phiên, dự án, lần tải và màn hình lịch đã yêu cầu. Thao tác mở từ lịch và tải lại sau khi lưu dùng dữ liệu Board của dự án. Đóng chi tiết giữ vị trí cuộn trong giới hạn dữ liệu hiện tại. Ca IntegratedCalendar_OpensServerContentAndKeepsCalendarAfterClosingDetail đã qua. Đã kiểm tra trực tiếp với Owner trên PostgreSQL local ngày 27/12/2026, mở và đóng chi tiết vẫn giữ lịch, ngày và từ khóa. [Test tự động trên PostgreSQL đã qua cả hai lượt sau khi sửa vòng đời cửa sổ](../dev-quick-login/bug-report.md).
