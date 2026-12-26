# Kiểm thử offline ngày 26/12/2026

Build mặc định gặp MSB3027/MSB3021 do phiên CreatorFlow đang mở khóa tệp đầu ra. Giữ nguyên phiên đó và chạy riêng các lệnh sau.

```powershell
dotnet build CreatorFlow.slnx --no-restore -m:1 -p:BaseOutputPath=bin/OfflineCheck/ -v:minimal
dotnet test tests/CreatorFlow.Api.Tests/CreatorFlow.Api.Tests.csproj --no-build --no-restore -p:BaseOutputPath=bin/OfflineCheck/ --filter "FullyQualifiedName!~CreatorFlow.Api.Tests.Database&TestCategory!=ApiLive" --logger "console;verbosity=minimal"
dotnet test tests/CreatorFlow.IntegrationTests/CreatorFlow.IntegrationTests.csproj --no-build --no-restore -p:BaseOutputPath=bin/OfflineCheck/ --filter "FullyQualifiedName!~CreatorFlow.IntegrationTests.Database&TestCategory!=ApiLive" --logger "console;verbosity=minimal"
```

Build thành công, 0 lỗi, 7 cảnh báo (3 CS8602, 3 CS0067, 1 CS8524). API đạt 538/538 và Integration đạt 556/556. Không có ca bị bỏ qua trong tập đã lọc.

## Thao tác trực tiếp trên bản OfflineCheck

- Chạy `CreatorFlow.exe --demo` với địa chỉ API không hợp lệ trong tiến trình thử. Vào thẳng Bảng sản xuất, không cần tài khoản.
- Kho nội dung có 35 mục trên 4 trang. Ngân hàng ý tưởng có 25 mục trên 3 trang. Trang cuối mỗi danh sách có 5 mục, nút Tiếp bị vô hiệu hóa. Tìm CNT-006 và “chợ sáng” từ trang sau đều về trang đầu, mở đúng CNT-006 và IDEA-012. Xóa lọc khôi phục danh sách.
- CNT-006 chưa xếp lịch dù có hạn 29/12. Chọn Chưa giữ Sẵn sàng. Chọn Đã đăng ghi ngày 26/12, giữ nguyên hạn và chuyển sang Đã xuất bản. Bỏ chọn ngày rồi lưu hiện “Nội dung đã xuất bản nên không thể thay đổi lịch đăng.” CNT-020 đóng hộp thoại bằng X giữ nguyên trạng thái. Chưa xác minh phím Esc do chưa chắc hộp thoại nhận phím.
- Sau khi đăng CNT-006 có 47 mốc, 17 chưa xếp lịch, 15 sắp đến hạn. Đã mở Tháng, Tuần, Ngày. Hai nhóm cuộn riêng, mở được CNT-029 sau cuộn. Phát hiện [lỗi khi mở chi tiết ở lịch ngày](bug-report.md).
- CNT-013 đã có lịch, xác nhận xuất bản sớm giữ ngày 31/12. Đóng và mở lại demo, CNT-006 và CNT-013 trở về Sẵn sàng. Lịch trở về 46 mốc, 18 chưa xếp lịch, 15 sắp đến hạn.

Đợt offline chưa chạy PostgreSQL, seed dev, đăng nhập dev, API thật hoặc kiểm chứng gửi nhắc lịch qua hệ thống thật.

## DayCheck

Build lại solution với `-p:BaseOutputPath=bin/DayCheck/`, 0 lỗi và 7 cảnh báo. Chạy lại nhóm IntegrationTests với bộ lọc `FullyQualifiedName~Calendar&FullyQualifiedName!~Database&TestCategory!=ApiLive`, đạt 12/12.

Trên bản `--demo` mới, dùng 6 mốc có sẵn ngày 31/12/2026. Mở CNT-002 làm lịch thu hẹp còn 5 dòng. Cuộn chuột và kéo thanh cuộn đều hiện mốc thứ sáu CNT-013, hai nhóm cuối và trang ngoài giữ nguyên. Bấm mốc cuối mở đúng CNT-013. Chuyển sang 30/12 trống rồi quay lại, danh sách bắt đầu từ CNT-008. Đóng chi tiết khi đã cuộn xuống cuối, cả 6 mốc hiện đủ và thanh cuộn tự ẩn.

## PostgreSQL dev local

- Tạo mới `creatorflow_dev` trên PostgreSQL 18 local, chạy 01 và 04–10. Trước seed có 4 nền tảng, 0 người dùng, 0 dự án.
- Chạy `--seed-dev` hai lần. Lần hai nhận diện bộ mẫu và không tạo trùng. Truy vấn sau đó xác nhận 3 tài khoản, 1 dự án, 35 nội dung, 25 ý tưởng. `DevSeedDatabaseTests` đạt 1/1, bao gồm 7 trạng thái và 5 lượt duyệt đang chờ.
- API local trả 200 cho kiểm tra sẵn sàng. Với từng tài khoản Owner, Manager và Creator, đăng nhập sai trả 401, đúng trả 200. JWT của mỗi tài khoản truy cập được dự án số 1, trả đúng vai trò và tải Board với HTTP 200. Không tài khoản nào là System Admin.
- WinForms khởi động ở màn hình đăng nhập với API local. Chưa thao tác đăng nhập bằng giao diện hoặc kiểm tra toàn bộ quyền ghi theo vai trò.

## Kiểm tra WinForms sau khi người dùng đăng nhập Owner

- Kho nội dung qua 4 trang, 5 mục cuối CNT-005 đến CNT-001. Tìm CNT-006 từ trang 4 trả về một mục ở trang 1, khóa Trước và Tiếp. Ngân hàng ý tưởng qua 3 trang, trang cuối IDEA-005 đến IDEA-001, Trước về đúng nhóm 015–006.
- CNT-006 chưa có lịch. Chọn Chưa vẫn Sẵn sàng. Chọn Đã đăng ghi một lần READY → PUBLISHED do người dùng 1 thực hiện. Truy vấn PostgreSQL xác nhận ngày dự kiến đăng 26/12/2026 và hạn 29/12/2026. Giữ nguyên kết quả này trên database dev.
- Lịch Tháng, Tuần, Ngày khớp truy vấn 47 mốc, 17 chưa xếp lịch và 15 sắp đến hạn. Tuần và Ngày hiện CNT-006 ngày 26/12. Ngày 25/12 cuộn đến mốc thứ 9 CNT-035, hai nhóm cuối cuộn riêng. Đã đưa lịch về hôm nay.
- [Lỗi chuyển về Board khi mở chi tiết từ lịch](calendar-navigation-bug-report.md) khiến không thể thử lịch hẹp cạnh chi tiết như ở --demo.
