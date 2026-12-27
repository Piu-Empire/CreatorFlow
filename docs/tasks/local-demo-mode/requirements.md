# Chế độ demo local cho CreatorFlow

## Mục tiêu

Cho phép mở ứng dụng WinForms để thử giao diện mà không cần tài khoản, kết nối mạng hoặc PostgreSQL. Dùng chung các màn hình và Service hiện có để kiểm tra các thay đổi trong [phân trang và lịch xuất bản](../pagination-publishing-calendar/requirements.md).

## Phạm vi

- Chạy bằng `dotnet run --project src/CreatorFlow -- --demo`. Chỉ khi chọn rõ chế độ này mới vào thẳng Bảng sản xuất của CreatorFlow Demo Project với Demo Owner. Tên dự án thể hiện rõ đây là dữ liệu mẫu.
- Khác luồng đăng nhập và chọn Project thông thường trong UX, phiên này dùng membership OWNER của Project mẫu trong RAM. Giữ kiểm tra quyền và chuyển bước tại Service. Không tạo tài khoản, phiên xác thực hay token thật.
- Tận dụng các repository InMemory. Không gọi Render, PostgreSQL, AI, email hoặc dịch vụ ngoài. Không sửa cấu hình kết nối. Các chức năng cần máy chủ nằm ngoài phạm vi demo và không được gửi yêu cầu thật.
- Project đang mở có tổng cộng 35 nội dung và 25 ý tưởng, đủ bảy giai đoạn sản xuất. Tạo dữ liệu theo ngày chạy, có và thiếu lịch đăng, hạn hôm qua, hôm nay, hai ngày tới và xa hơn. Mỗi nhóm dưới lịch có đủ thẻ để cuộn.
- Chuẩn bị bài Sẵn sàng có và chưa có lịch, bài đăng sớm trước deadline và bài đã xuất bản thiếu lịch để kiểm tra các tình huống đã báo. Thay đổi dữ liệu demo chỉ tồn tại đến khi đóng ứng dụng.
- Giữ nguyên chế độ chạy mặc định, tham số --test hiện có và dữ liệu mặc định của các bộ kiểm thử khác. Không tự chuyển sang demo khi đăng nhập hoặc kết nối thất bại.

## Đã duyệt — phương án B kèm --demo

Giữ lối vào nhanh --demo với Demo Owner. Bổ sung đăng nhập thật qua API local để dev thử từng quyền OWNER, MANAGER và CREATOR trên cùng bộ dữ liệu PostgreSQL.

- **Đăng nhập thật qua API local.** Dùng màn hình email và mật khẩu hiện có. Tạo tài khoản dev có hash mật khẩu hợp lệ, Project, membership và dữ liệu mẫu trong PostgreSQL dev riêng. Chạy seed lại không tạo trùng hoặc ghi đè dữ liệu đã sửa. Không commit mật khẩu, không dùng Render. Xác nhận đúng môi trường và xin phép riêng trước khi ghi database. Dữ liệu PostgreSQL giữ lại sau khi đóng ứng dụng. Quy tắc reset chỉ áp dụng cho --demo.

Cả hai chế độ dùng bộ 35 nội dung và 25 ý tưởng nêu trên, có phân công cho Creator và nội dung chờ duyệt để kiểm tra quyền. Không cấp quyền dev cho tài khoản thật hoặc thêm lối đăng nhập đặc biệt trên máy chủ dùng chung.

## Giả định

Ưu tiên bốn màn hình Bảng sản xuất, Kho nội dung, Ngân hàng ý tưởng và Lịch xuất bản cùng Chi tiết nội dung. Không mô phỏng toàn bộ hệ thống quản trị, báo cáo hoặc thông báo máy chủ.

## Tiêu chí nghiệm thu

1. Build thành công. Mở --demo không cần đăng nhập hay cấu hình API hợp lệ. Chạy thông thường vẫn vào màn hình xác thực.
2. Trên giao diện thật, Kho nội dung có 4 trang và Ngân hàng ý tưởng có 3 trang, trang cuối mỗi bảng có 5 mục. Thử Trước/Tiếp, số trang, tìm kiếm, lọc, xóa lọc và mở đúng mục.
3. Kiểm tra lịch tháng, tuần, ngày. Cuộn từng nhóm bằng bánh xe và kéo thanh cuộn, mở đúng thẻ cuối, kiểm tra ở cửa sổ thu nhỏ. Đối chiếu số lượng, ngưỡng hạn và loại bài đã xuất bản.
4. Từ Board và Chi tiết, thử hủy và xác nhận xuất bản bài thiếu ngày. Kiểm tra ngày tự điền, giữ deadline, giữ lịch đã có, cập nhật lịch và thông báo khi sửa lịch bài đã đăng.
5. Đóng rồi mở lại --demo để kiểm tra dữ liệu được khôi phục. Ghi kết quả quan sát và giới hạn kiểm chứng. Các ca offline không ghi dữ liệu thật, không chạy test PostgreSQL.
6. Với PostgreSQL dev đã được phép sử dụng, kiểm tra seed lặp, đăng nhập đúng/sai, quyền theo Project của ba tài khoản và dữ liệu còn sau khi mở lại.
