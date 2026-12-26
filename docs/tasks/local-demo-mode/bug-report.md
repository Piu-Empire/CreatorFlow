# Lịch ngày bị khuất mốc khi mở chi tiết

Phát hiện khi kiểm thử WinForms `--demo` ngày 26/12/2026. Đã sửa và [kiểm tra lại trên bản DayCheck](test-results.md#daycheck).

## Tái hiện

1. Mở demo ở cửa sổ khoảng 1536 × 864. Chuyển CNT-006 từ Sẵn sàng sang Đã xuất bản và chọn Đã đăng.
2. Mở Lịch xuất bản → Ngày → Hôm nay. Có 5 hạn của CNT-003, 009, 015, 027, 033 và mốc đăng CNT-006.
3. Mở CNT-002 từ Chưa xếp lịch. Thanh tìm kiếm xuống hàng. Thử cuộn trên danh sách mốc trong ngày.

Mong đợi có thể xem và mở cả 6 mốc. Thực tế chỉ còn 5 hạn, không có chỉ báo hay thanh cuộn cho phần còn lại. Cuộn trang ngoài không hiện CNT-006. Đóng chi tiết thì mốc đăng hiện lại. Người dùng có thể bỏ sót lịch đăng, dữ liệu vẫn còn.

## Nguyên nhân và đề xuất

Trong `src/CreatorFlow/Controls/CalendarGridView.cs`, dòng 38–39 và 145 trừ chiều cao hai nhóm cuối lịch khỏi vùng vẽ. Khi vùng này thu nhỏ, `PaintDay` dừng ngay ở dòng 279 nếu mốc vượt đáy và luôn bắt đầu từ mốc đầu. `OnMouseWheel` dòng 111–114 bỏ qua vùng phía trên hai nhóm. Vì vậy không thể tiếp cận các mốc bị khuất trong bố cục này.

Đề xuất chỉ thêm cuộn dọc cho danh sách mốc ở chế độ Ngày khi tràn, giữ cố định tiêu đề và hai nhóm cuối. Đặt lại vị trí khi đổi ngày hoặc lọc, giới hạn vị trí khi đổi kích thước. Kiểm tra bấm đúng nội dung sau cuộn, tránh cuộn đồng thời trang ngoài và hai nhóm cuối. Thử lại với 0, 1, 6 và nhiều mốc, mở/đóng chi tiết và chuyển Tháng/Tuần/Ngày. Không thay đổi dữ liệu hay quy tắc xuất bản.
