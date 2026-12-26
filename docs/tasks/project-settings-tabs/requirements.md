# Yêu cầu: Cài đặt dự án — 6 tab thống nhất inline và 3 tab Vai trò / Nền tảng / Thẻ

## Phần A (v2, đang chờ duyệt): Thống nhất điều hướng và hiển thị inline cả 6 tab

Nguồn: lệnh chốt và 6 mockup người dùng gửi ngày 2026-12-26. Nguyên tắc: **đồng bộ cách sử dụng, không đồng nhất máy móc bố cục và không làm mất chức năng hiện có**.

### Bối cảnh đã xác minh trên code (nhánh `feature/project-settings-roles-platforms-tags`)
- `ProjectSettingsControl` hiện có 6 tab, nhưng cơ chế điều hướng đang lệch nhau:
  - `Quản lý dự án` hiện inline 3 card danh sách Project (`currentCard`, `activeCard`, `archivedCard`) + `danger` (`DangerCard`, chỉ OWNER thấy) qua `ShowManageTab()`.
  - `Thành viên` bấm vào `LeaveSettingsTabs()` rồi phát `MembersRequested` → `BoardForm.OpenProjectMembers()` mở `ProjectMembersDialog`. `SetBusy` đang khóa tab này với non-owner (`memberEntry.Enabled = owner`, nhãn `MembersOwnerOnly`).
  - `Lời mời` chỉ clickable khi `invitationsAvailable`, bấm vào phát `InvitationRequested` → `BoardForm.OpenProjectSettings()` mở `InviteMemberDialog`. Cũng bị khóa với non-owner (`InvitationsOwnerOnly`) và bị gán tooltip `Chưa khả dụng` khi `invitationsAvailable == false`.
  - `Vai trò và quyền`, `Nền tảng`, `Thẻ` đã inline qua `ProjectSettingsTabContent` (`Roles`, `Platforms`, `Tags`); mỗi lần bấm lại gọi `LoadAsync` tải lại API dù chưa đổi Project.
  - Nút `Đổi vai trò` trong tab Vai trò (`ChangeRoleRequested`) hiện phát `MembersRequested` → mở popup thay vì chuyển tab.
- Quyền ở Backend hiện tại (đã đọc mã nguồn, không phỏng đoán):
  - `ProjectMembersService.ListAsync` (`GET /api/projects/{id}/members`) đang gọi `Owner(members.ActorRole)` → MANAGER/CREATOR nhận **403**. SQL `ProjectRepository.ListMembersAsync` chỉ trả dữ liệu khi actor là `project_members` active (`actor.is_active`), non-member nhận `null` → 404. `UpdateRoleAsync` / `RemoveAsync` đều OWNER-only.
  - `InvitationRules.CanViewInvitations` và `CanInvite` đều chỉ `ProjectRole.Owner` → non-owner `GET /invitations` nhận 403.
- Dialog legacy còn điểm vào ngoài tab Settings:
  - `InviteMemberDialog` vẫn được `BoardForm.OpenProjectSettings()` dùng cho nhánh `projects is null` (`BoardForm.cs:227`, sidebar `ProjectSettingsRequested`). **Bắt buộc giữ wrapper dialog này.**
  - `ProjectMembersDialog` sau khi inline sẽ không còn điểm gọi từ tab Settings; vẫn giữ class dạng wrapper mỏng và cập nhật các test reflection hiện có (`LocalizedScreenTests`).

### Quyết định chốt của người dùng
1. Cả 6 tab dùng chung một cơ chế chọn tab, nội dung hiển thị inline cùng một vùng bên dưới tab bar; không dùng popup để điều hướng giữa các tab. Vẫn cho phép dialog/MessageBox xác nhận thao tác nguy hiểm (gỡ thành viên, xóa tag, archive/xóa project).
2. Chọn phương án A cho non-owner: không vô hiệu hóa cả tab chỉ vì không phải Owner; tách quyền xem và quyền chỉnh sửa; Backend vẫn kiểm tra quyền trên mọi request.
   - `Thành viên`: non-owner được bấm vào tab. Quyền đọc danh sách phụ thuộc quyết định duy nhất ở plan mục 8 (khuyến nghị: member active được đọc danh sách read-only, ghi vẫn OWNER-only; nếu giữ backend Owner-only thì non-owner thấy trạng thái không có quyền rõ ràng trong tab, tab vẫn bấm được). Nút đổi vai trò/gỡ chỉ thao tác được với OWNER.
   - `Lời mời`: non-owner vẫn bấm được tab và thấy trạng thái/lý do không được phép gửi hoặc xem lời mời (vì `CanViewInvitations` là OWNER-only), form gửi bị khóa. Khi backend lời mời không khả dụng (`IInvitationBackend` null / offline): tab vẫn hiển thị, hiện lý do rõ ràng, không gán tooltip chung chung `Chưa khả dụng` mà không giải thích.
3. Giữ nguyên bố cục hiện tại của tab `Quản lý dự án` (3 card + Danger Zone, không ép số card hay bố cục giống mockup minh họa).
4. Chuyển `Thành viên` và `Lời mời` thành panel inline tái sử dụng logic nghiệp vụ hiện có (`ProjectApiFacade`, `IInvitationBackend`, revalidate context, xử lý lỗi 409/5xx, bảo toàn bất biến last-owner). Dialog cũ giữ dạng wrapper nếu còn luồng khác dùng.
5. Nút `Đổi vai trò` ở tab `Vai trò và quyền` chuyển sang tab `Thành viên` inline, không mở dialog.
6. Trạng thái và đồng bộ:
   - Mỗi tab có đủ trạng thái: đang tải, lỗi (kèm thử lại khi phù hợp), trống, thành công, không có quyền / backend không khả dụng.
   - Chuyển tab liên tục: kết quả bất đồng bộ của tab/dự án cũ không được ghi đè lên tab/dự án mới (hủy CTS + kiểm `tabLoadVersion`/`sequence` + `ProjectId` + `Context.Generation` trước khi apply dữ liệu hoặc banner lỗi).
   - Chuyển dự án: hủy yêu cầu đang chạy của tab, xóa dữ liệu/cache thuộc dự án cũ trước khi tải dữ liệu dự án mới.
   - Thao tác đang xử lý: chặn double-submit gửi lời mời, đổi vai trò, gỡ thành viên (và giữ chống double-submit hiện có cho tag/platform).
   - Thay đổi quyền: sau đổi vai trò / `RevalidateAsync` thành công, cập nhật ngay trạng thái quyền của các tab đang mở (`isOwner`, `canManage`, nút ghi), không bắt đóng/mở lại Settings; nếu chính user hiện tại mất quyền Owner thì chuyển UI sang read-only thay vì gọi `Close()` như dialog.
   - Không tải lại dữ liệu không cần thiết khi bấm qua lại tab đã tải của cùng `(ProjectId, Role)` và chưa dirty/invalidate; có reload khi người dùng bấm làm mới hoặc sau mutation cần đồng bộ.
   - Không đăng ký event trùng lặp trên control sống lâu; panel được tái sử dụng qua các lần chuyển tab, không new lại mỗi lần bấm.
   - Chuyển nội dung nhẹ, đồng nhất, không animate cả trang/tab bar và không giật layout.
7. Tương thích và kiểm thử: giữ các luồng legacy thực sự còn dùng; bổ sung/cập nhật test cho cả 6 tab, phân quyền xem/ghi, chuyển dự án giữa chừng, chuyển tab liên tục, lỗi/không khả dụng backend, VI/EN. Không thêm vai trò mới, không đổi nghiệp vụ ngoài quyết định quyền đọc thành viên đã nêu.

### Ràng buộc bổ sung khi duyệt v4 (người dùng xác nhận 2026-12-26)
- `OWNER`, `MANAGER`, `CREATOR` có membership `is_active` đều được `GET /members`; chỉ `OWNER` được đổi vai trò, gỡ thành viên, gửi và xem lịch sử lời mỜi.
- NgườI ngoài dự án / membership inactive không được truy cập danh sách (404). System Admin không được tự động vượt quyền Project role.
- Non-owner chỉ nhận DTO thông tin thành viên cần thiết (`UserId`, `DisplayName`, `Email`, `Role`, `JoinedAt`), không trả dữ liệu nhạy cảm/xác thực dư thừa; giữ nguyên cơ chế bảo vệ Owner cuối cùng; không tạo migration mới.
- Nút `Đổi vai trò` chỉ hiện cho OWNER; non-owner ở tab Vai trò nếu có nút điều hướng thì nhãn là `Xem thành viên`.
- Xử lý cache khi đổi quyền, mất membership hoặc chuyển dự án. Không coi việc hủy/cancel request phía client là đảm bảo backend chưa thực hiện mutation (mutation dùng vòng đờI riêng, không tự retry, kết quả mơ hồ thì đọc lại đối soát).
- Phân biệt chính xác 4 loại lỗi trong UI: API endpoint chưa deploy, schema/migration chưa sẵn sàng, lỗi phân quyền (403), project không tồn tại/không còn quyền (`project_not_found`).

---

## Phần B (v1 — đã triển khai TASK-01..05): Hoàn thiện 3 tab Vai trò và quyền / Nền tảng / Thẻ

### Bối cảnh đã xác minh
- Trước v1, chỉ `Thành viên` và `Lời mời` bấm được; `Vai trò & quyền`, `Nền tảng`, `Tags` (`Thẻ`) bị placeholder `Unavailable`.
- `docs/ux-ui/CreatorFlow_UX.md` §9 mô tả đủ nội dung Settings.
- `tags(project_id, name)` có sẵn; `platforms` global nên v1 đã tạo script `database/11_project_platforms.sql` (bảng `project_platforms`, **chưa tự apply** lên DB chung).

### Mục tiêu đã chốt ở v1 (giữ nguyên)
1. **Vai trò và quyền**: ma trận quyền OWNER / MANAGER / CREATOR, phân biệt System Admin với Project role.
2. **Nền tảng**: xem/bật tắt nền tảng theo Project; OWNER/MANAGER ghi, CREATOR chỉ đọc; chưa apply migration thì báo rõ chưa sẵn sàng.
3. **Thẻ**: CRUD Tag dùng chung Project qua `tags`; OWNER/MANAGER ghi, CREATOR chỉ đọc; xóa có xác nhận cascade; trùng tên 409, tên 1..80 ký tự.

### Nguyên tắc bắt buộc chung (áp dụng cả v1 và v2)
- Kiến trúc `WinForms UI → Service/Facade → API/Backend Service → Repository → Npgsql → PostgreSQL`; client không chứa SQL.
- Kiểm quyền ở Backend Service, UI chỉ phản ánh quyền. Giữ bất biến: System Admin tách Project role; Owner có membership OWNER; tối thiểu một Owner active; password chỉ hash; SQL parameterized.
- Giao diện theo `docs/ux-ui/creatorflow-ui-styleguide.html` và `docs/ux-ui/CreatorFlow_UX.md` §9; i18n đủ `Strings.resx` (vi) và `Strings.en-US.resx` (en).
- Không tự apply migration, không ghi/xóa DB chung khi chưa được phép. Trước khi chạy build/test/ứng dụng sau thay đổi phải tuân thủ cổng duyệt `post-change-test-workflow` trong AGENTS.md.
