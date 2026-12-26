# Test lịch trên PostgreSQL dừng khi kiểm tra chi tiết CNT-002

## Tái hiện

Chạy `scripts/Start-CreatorFlowDev.ps1 -Verify` với database mẫu trên PostgreSQL 18. Lần đầu, một tác vụ vượt giới hạn 5 giây của Complete trong khi máy đang build. Hai lượt chạy riêng và một lượt dùng đúng chứng chỉ của API đang chạy từ shortcut đều đi qua đăng nhập và kiểm tra vai trò, chọn đúng thẻ CNT-002, sau đó dừng ở ProjectShellTests.cs dòng 565 vì _detailLoaded bằng false. Chưa chạy tới kiểm tra sau khi đóng chi tiết trong các lượt này.

## Bằng chứng và giới hạn kết luận

- VerifyCalendarDetail dừng chờ ngay khi _current khác null (dòng 563), kiểm tra ID rồi đọc _detailLoaded. ContentDetailPanel.LoadContent gán _current ở dòng 738, tiếp đó nạp nền tảng, thành viên, quyền và chi tiết. Đến dòng 779 mới gán _detailLoaded, cuối hàm mới đặt _isLoading về false. Điều kiện chờ hiện tại chỉ xác nhận đã bắt đầu nạp thẻ.
- Bài test offline với HTTP giả lập đã qua. Gọi độc lập các lớp ApiBoardBackend và ApiContentDetailBackend của bản Debug trên API HTTPS 5187 cho cả ba tài khoản đều nhận 35 thẻ và đọc được CNT-002 ở giai đoạn Script. API 5080 cũng trả HTTP 200 cho nội dung này.
- Chưa phân biệt được test đọc quá sớm với trường hợp luồng UI gặp lỗi sau khi gán _current. Chưa có bằng chứng cho thấy ứng dụng thật chuyển về Board sau bản sửa.

## Phương án đã duyệt và áp dụng

Sửa riêng test để khởi tạo ngữ cảnh WinForms trên luồng STA trước khi gọi bất đồng bộ, chờ đúng thẻ và kết thúc tải với thời hạn rõ ràng. Ghi bước thất bại và trạng thái tải, vẫn bắt buộc kiểm tra chi tiết thành công, cùng instance lịch, ngày và bộ lọc trước và sau khi đóng. Tách kiểm tra đăng nhập khỏi test lịch để lỗi ở lịch không che kết quả sai mật khẩu và chứng chỉ. Chạy lại trên PostgreSQL local. Nếu lỗi vẫn còn, ghi ngoại lệ của luồng tải để xác định nguyên nhân trước khi sửa ứng dụng.

Không chỉ tăng thời gian chờ hoặc bỏ điều kiện nạp chi tiết. Hai thay đổi đó có thể che lỗi giao diện thật. Không thay đổi dữ liệu mẫu hay quyền.

## Kiểm tra lại ngày 27/12/2026

Đã tách kiểm tra đăng nhập, chờ đúng mã thẻ, _isLoading bằng false và _detailLoaded bằng true. Kiểm tra thêm ngày, chế độ xem, từ khóa và việc xóa thẻ hiện hành lúc đóng chi tiết. Hai test đăng nhập qua bộ lọc LocalDevSession đều qua. Test lịch với HTTP giả lập qua. Phiên Owner thật trên cổng 5187 mở được CNT-002, giữ lịch Ngày 26/12 cùng từ khóa sau khi đóng.

### Lỗi còn lại trong tiến trình test

LocalDevSession_OwnerKeepsCalendarWhenOpeningDetail hết hạn tại RunSta, ProjectShellTests.cs dòng 940 sau 60 giây, cả khi chạy chung và chạy riêng trên API local. Mẫu dotnet-stack đầu tiên của testhost 16644 ở VerifyCalendarDetail → WaitFor. Mẫu tiếp theo của luồng STA 0x8634 nằm trong BoardForm.Dispose → ContentDetailPanel.Dispose → ScriptEditorControl.Dispose → TextBox.Dispose → Windows.Win32.PInvoke.SHAutoComplete.

RunSta chỉ ghi nhận ngoại lệ sau khi thoát action. Khối using của BoardForm phải hoàn tất Dispose trước đó. Vì vậy khi việc giải phóng bị kẹt, chỉ thấy timeout của Thread.Join. Chưa xác định chắc nguyên nhân sâu hơn của lệnh native hoặc bước kiểm tra nào đã hoàn tất trước Dispose. Chưa thể coi bài test lịch PostgreSQL là đạt.

### Phương án đã duyệt

Giới hạn thay đổi trong ProjectShellTests. Chạy cửa sổ test trên luồng STA có vòng lặp Application.Run thật, khởi tạo handle và thực hiện các bước từ luồng UI. Tách ghi nhận kết quả mở, đóng và giải phóng cửa sổ, ghi lỗi trước khi cleanup. Đóng cửa sổ trên luồng sở hữu khi vòng lặp vẫn hoạt động. Đặt giới hạn thời gian riêng để báo đúng bước, giữ kiểm tra Dispose và đầy đủ điều kiện lịch. Rủi ro cần kiểm soát gồm giành tiêu điểm phiên Owner, rò rỉ cửa sổ và timer. Chạy lại test độc lập rồi chạy cả nhóm LocalDevSession. Không thay đổi ScriptEditorControl hoặc nghiệp vụ vì lỗi mới chỉ tái hiện trong testhost.

### Đã kiểm chứng ngày 27/12/2026

Hai ca lịch dùng vòng lặp Application.Run trên STA và chờ bất đồng bộ. Ca live tạo handle ẩn, đóng BoardForm trên luồng sở hữu và kiểm tra IsDisposed trước khi thoát vòng lặp. Bài test ghi lại từng bước, giới hạn 50 giây cho khởi tạo và kiểm tra, 10 giây cho đóng cửa sổ và kết thúc luồng. Lỗi treo không tái hiện trong hai lượt chạy live. Không thay đổi mã ứng dụng. Xem [kết quả](test-results.md).
