# Phân trang và lịch xuất bản

Chờ duyệt yêu cầu và [báo cáo lỗi](bug-report.md).

## Mục tiêu và phạm vi

Giúp người dùng duyệt hai danh sách dài, phân biệt hạn sản xuất với lịch đăng và xác nhận việc đăng thực tế. Giữ Project, quyền tại Service và luồng mở chi tiết theo CreatorFlow_UX.md § Calendar. Bổ sung hai nhóm dưới lịch và xác nhận xuất bản vào luồng hiện có. Dùng mẫu phân trang, hộp thoại và kiểu chữ của UI Style Guide, hỗ trợ Việt/Anh.

## Tiêu chí hoàn thành

1. Kho nội dung và Ngân hàng ý tưởng có thanh phân trang ở chân bảng, hiện khoảng mục, tổng sau lọc, trang hiện tại, Trước/Tiếp và số trang. Khóa nút ở biên. Tìm, lọc và sắp xếp trên toàn bộ kết quả trước khi chia trang. Đổi điều kiện về trang đầu, xóa mục cuối trang thì lùi về trang hợp lệ. Mở đúng mục sau chuyển trang. Kiểm tra cả danh sách rỗng và chỉ có một trang.
2. Khi thay đổi hoặc bỏ ngày đăng của nội dung đã xuất bản, giữ khóa và báo “Nội dung đã xuất bản nên không thể thay đổi lịch đăng.” Các lỗi khác giữ đúng ngữ cảnh.
3. Ở mọi điểm chuyển Sẵn sàng → Đã xuất bản, nếu thiếu ngày dự kiến đăng, hỏi “Bạn đã đăng nội dung này chưa?”. Chọn “Chưa” hoặc đóng thì giữ nguyên trạng thái, ngày và lịch sử. Chọn “Đã đăng” thì điền hôm nay và ghi trạng thái cùng lịch sử trong một giao dịch. Nếu đã có ngày thì giữ nguyên và đi theo luồng hiện tại. Không tự đăng lên nền tảng.
4. Sau khi xuất bản, không phát sinh nhắc đăng hay nhắc hạn mới cho nội dung đó. Không xóa thông báo cũ hoặc tắt thông báo không liên quan.
5. Dưới lịch tháng/tuần/ngày, “Chưa xếp lịch” gồm nội dung đang làm thiếu ngày dự kiến đăng, kể cả đã có deadline. “Sắp đến hạn” dùng hạn hoàn thành của nội dung, gần nhất trước, hiện ngày hạn. Loại nội dung đã xuất bản hoặc lưu trữ khỏi cả hai nhóm, kể cả dữ liệu cũ thiếu ngày. Giữ các mốc trên lưới lịch.
6. Hai nhóm dùng cùng bộ lọc và tìm kiếm của lịch, mỗi nhóm có số lượng và cuộn dọc độc lập bằng bánh xe hoặc kéo thanh cuộn khi tràn. Xem được cả mục cuối và mở đúng chi tiết. Một nội dung có thể thuộc cả hai nhóm, chỉ hiện một lần trong từng nhóm. Đổi bộ lọc cập nhật số lượng và vị trí cuộn.

## Giả định cần duyệt

- 10 mục/trang, vẫn hiện thanh phân trang khi chỉ có một trang.
- Sắp đến hạn tính từ hôm nay đến hết hai ngày tới, theo ngưỡng nhắc hạn hiện có. Không gộp quá hạn.
- Chỉ khi xác nhận đã đăng và ngày đăng trống mới cho phép tự điền hôm nay sớm hơn deadline. Giữ nguyên deadline và quy tắc nhập lịch thủ công.
- Với dữ liệu cũ đã xuất bản thiếu ngày, chỉ loại khỏi nhóm cần xử lý. Không gán ngày hôm nay cho bài cũ, không sửa dữ liệu hàng loạt, không đổi schema.

## Câu hỏi mở

Có duyệt các giả định trên, đặc biệt ngoại lệ đăng sớm và khoảng sắp đến hạn, hay cần điều chỉnh?
