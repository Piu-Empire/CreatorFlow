---
plan:
  id: PLAN-PROJECT-SETTINGS-TABS
  name: "Thống nhất điều hướng và nội dung inline cả 6 tab Cài đặt dự án"
  level: L
  status: in_progress
  approved_at: 2026-12-26T15:32:33+07:00
  version: 6
---

<!-- NEXT:START -->
> TASK-06..11 đã hoàn tất và được xác minh bằng build Release + 2 suite test non-DB (API 530/530, Integration 567/567). BUG-1 và BUG-2 đã sửa và xác minh (xem `bug-report.md`). Plan giữ `in_progress` vì 2 phép kiểm DB thật còn `not_run`: apply `database/11_project_platforms.sql` trên DB được duyệt, test DB/ApiLive và kiểm tra trực quan app — đều chờ người dùng duyệt riêng.
<!-- NEXT:END -->

## Skills áp dụng
Không có.

## 1. Mục tiêu và nghiệm thu
- Vấn đề đã xác minh trên code:
  - `ProjectSettingsControl.cs:137-148,415-424,563-622` điều hướng lệch: tab `Thành viên`/`Lời mời` gọi `LeaveSettingsTabs()` rồi phát `MembersRequested`/`InvitationRequested` mở popup qua `BoardForm`, đồng thời bị `Enabled = owner` và đổi nhãn `MembersOwnerOnly`/`InvitationsOwnerOnly` với non-owner; `Lời mời` bị tooltip `Chưa khả dụng` khi `invitationsAvailable == false`.
  - Nút `Đổi vai trò` ở tab Vai trò (`ProjectSettingsControl.cs:158`) phát `MembersRequested` mở `ProjectMembersDialog` thay vì chuyển tab.
  - `ProjectMembersService.ListAsync` hiện gọi `Owner(members.ActorRole)` nên non-owner gọi `GET /members` bị 403; `InvitationRules.CanViewInvitations`/`CanInvite` đều OWNER-only.
  - `SelectSettingsTab` luôn gọi `LoadSettingsTabAsync` → tải lại API khi bấm qua lại tab đã tải.
- Đạt khi (v2):
  - Cả 6 tab bấm được với mọi role, dùng chung một hàm chọn tab và cùng vùng nội dung inline dưới tab bar; đúng lúc chỉ có 1 tab `Selected` và 1 vùng nội dung active; không mở popup để điều hướng giữa các tab.
  - Non-owner không bị khóa tab `Thành viên`/`Lời mời`; quyền xem và quyền chỉnh sửa tách bạch, mọi thao tác ghi vẫn bị Backend từ chối (403) khi không đủ quyền.
  - Tab `Quản lý dự án` giữ nguyên bố cục hiện có (3 card `currentCard`/`activeCard`/`archivedCard` + `DangerCard`), không ép bố cục theo mockup minh họa. Dialog xác nhận thao tác nguy hiểm (gỡ thành viên, xóa tag, archive/delete) vẫn hoạt động.
  - Nút `Đổi vai trò` ở tab Vai trò chuyển sang tab `Thành viên` inline.
  - Đủ trạng thái loading/error/empty/success/no-permission/unavailable; an toàn khi chuyển tab nhanh, chuyển dự án giữa chừng, đổi quyền trong lúc async; chặn double-submit gửi lời mời/đổi vai trò/gỡ thành viên; không reload dư thừa, không đăng ký event trùng.
  - Luồng legacy còn dùng (`BoardForm.cs:227` → `OpenProjectSettings()` mở `InviteMemberDialog`) và `LocalizedScreenTests` vẫn chạy đúng.
  - Không thêm vai trò mới, không đổi logic nghiệp vụ ngoài quyết định quyền đọc thành viên được duyệt; i18n VI/EN đủ key.
- Kết quả v1 cần giữ (đã `done`): 3 tab Vai trò/Nền tảng/Thẻ có nội dung và phân quyền Service hiện hữu, build và 1086 test đã pass tại checkpoint trước.

## 2. Phạm vi và rủi ro
- Phạm vi v2:
  - Chủ yếu ở client WinForms: `ProjectSettingsControl`, `ProjectSettingsTabContent`, 2 panel inline mới cho Thành viên/Lời mời, wrapper `ProjectMembersDialog`/`InviteMemberDialog`, wiring ở `BoardForm.Projects.cs`, `Strings*.resx` và test client.
  - Backend: mặc định **không đổi** trừ `ProjectMembersService.ListAsync` nếu người dùng duyệt phương án mở quyền đọc ở mục 8 (TASK-09). Không đổi `UpdateRoleAsync`, `RemoveAsync`, `InvitationRules`, không thêm bảng/migration mới.
- Rủi ro và cách xử lý:
  1. Lệch layout/selected state khi thêm 2 tab inline: gom mọi `SettingsTabItem` vào một `Dictionary<ProjectSettingsTabKind, SettingsTabItem>` và một vùng chứa/panel active thống nhất; giữ nguyên `SettingsTabBar` và `ArrangeItems`, chỉ tính bounds nội dung trong `ArrangePage`.
  2. Phá `LocalizedScreenTests` (reflection vào `AddMember`, `ApplyMonochromeEditorialLayout` trên `ProjectMembersDialog`): khi tách panel, cập nhật test trỏ đúng panel/wrapper hoặc giữ lớp forward tối thiểu ở wrapper; chạy lại bộ test này.
  3. Chạy sai `Close()` của Form khi user tự mất quyền Owner trong lúc inline: logic trong panel không gọi `Close()` Form; phát sự kiện/báo về `ProjectSettingsControl` để cập nhật lại `role`, làm mới quyền các tab hoặc `ProjectUnavailable` nếu mất quyền truy cập Project.
  4. Kết quả API của dự án/tab cũ trả về sau khi đã chuyển: mọi apply UI sau `await` phải kiểm `!IsDisposed`, token chưa cancel, `ProjectId` và `projects.Context.Generation` còn khớp, và với load theo tab kiểm thêm `activeSettingsTab`/`tabLoadVersion` (hoặc stamp cache của đúng tab đó, chỉ ghi vào panel không active nhưng cùng project).
  5. Đụng chung file với thay đổi chưa commit của v1: làm việc trên chính working tree hiện tại, không revert/reset các thay đổi v1 đang có.

## 3. File liên quan
| File | Hành động | Mục đích |
|---|---|---|
| `docs/ux-ui/CreatorFlow_UX.md` | CHỈ ĐỌC | Đối chiếu §9 Roles & Permissions / Members / Invitations / Platforms / Tags |
| `docs/ux-ui/creatorflow-ui-styleguide.html` | CHỈ ĐỌC | Chuẩn màu, font, spacing, card, button, banner trạng thái |
| `src/CreatorFlow/Controls/ProjectSettingsControl.cs` | SỬA | Thống nhất điều hướng 6 tab inline, cache stamp, async guards, đổi quyền động |
| `src/CreatorFlow/Controls/ProjectSettingsCardPanel.cs` | TẠO | Interface `IProjectSettingsTabPanel`, helper card nền chung và `ProjectSettingsErrorClassifier` phân loại lỗi settings |
| `src/CreatorFlow/Controls/ProjectSettingsTabContent.cs` | SỬA | Hợp đồng panel chung, chuyển tab cho nút Đổi vai trò, chống double-submit và check projectId/generation |
| `src/CreatorFlow/Controls/ProjectMembersPanel.cs` | TẠO | Panel inline danh sách thành viên + đổi vai trò/gỡ (OWNER) tách logic từ dialog |
| `src/CreatorFlow/Controls/ProjectInvitationsPanel.cs` | TẠO | Panel inline gửi lời mời + lịch sử lời mời và trạng thái không quyền/không khả dụng |
| `src/CreatorFlow/Forms/ProjectSettings/ProjectMembersDialog.cs` | SỬA | Wrapper mỏng host `ProjectMembersPanel` cho luồng legacy/test |
| `src/CreatorFlow/Forms/ProjectSettings/InviteMemberDialog.cs` | SỬA | Wrapper mỏng host `ProjectInvitationsPanel`, giữ luồng legacy `OpenProjectSettings` |
| `src/CreatorFlow/Forms/ProjectSettings/ProjectMembersDialog.Designer.cs` | SỬA | Đơn giản hóa Designer cho wrapper host `ProjectMembersPanel` + reload/close |
| `src/CreatorFlow/Forms/ProjectSettings/InviteMemberDialog.Designer.cs` | SỬA | Đơn giản hóa Designer cho wrapper host `ProjectInvitationsPanel` + nút Đóng |
| `src/CreatorFlow/Forms/Board/BoardForm.Projects.cs` | SỬA | Truyền `IInvitationBackend?` vào Settings, bỏ mở popup khi bấm tab Thành viên/Lời mời |
| `src/CreatorFlow/Forms/Board/BoardForm.cs` | CHỈ ĐỌC | Giữ nguyên `OpenProjectSettings()` phục vụ nhánh `projects is null` và `OpenProjectMembers()` nếu còn dùng |
| `src/CreatorFlow/Services/ProjectApiFacade.cs` | SỬA | Đã bổ sung API platforms/tags ở v1; v2 tái dùng các method members hiện có |
| `src/CreatorFlow/Resources/Strings.resx` | SỬA | Key VI cho trạng thái quyền, backend lời mời không khả dụng, trạng thái panel |
| `src/CreatorFlow/Resources/Strings.en-US.resx` | SỬA | Key EN tương ứng các key mới |
| `src/CreatorFlow.Api/Services/Projects/ProjectMembersService.cs` | SỬA | Chỉ khi duyệt mục 8 phương án 1: `ListAsync` cho member active đọc; ghi vẫn `Owner(...)` |
| `database/11_project_platforms.sql` | TẠO | Migration v1 đã tạo, không sửa và không tự apply |
| `deploy/database/schema-manifest.md` | SỬA | Đã ghi nhận manifest ở v1, giữ nguyên |
| `src/CreatorFlow.Contracts/Projects/ProjectSettingsContracts.cs` | TẠO | DTO platforms/tags v1, không đổi |
| `src/CreatorFlow/ApiClients/ApiClient.Auth.cs` | SỬA | Thêm `"tag_exists"` và `"schema_not_ready"` vào whitelist `code` đọc từ ProblemDetails |
| `src/CreatorFlow.Api/Repositories/Projects/IProjectSettingsRepository.cs` | TẠO | Interface repository v1, không đổi |
| `src/CreatorFlow.Api/Repositories/Projects/ProjectSettingsRepository.cs` | TẠO | Repository Npgsql v1, không đổi |
| `src/CreatorFlow.Api/Services/Projects/ProjectSettingsService.cs` | TẠO | Service platforms/tags v1; bổ sung bắt lỗi bảng thiếu (`UndefinedTable`/`UndefinedColumn`) → code `schema_not_ready` (503) để client phân biệt schema chưa sẵn sàng |
| `src/CreatorFlow.Api/Program.cs` | SỬA | Đã đăng ký DI ở v1, không đổi thêm |
| `src/CreatorFlow.Api/Endpoints/ProjectEndpoints.cs` | SỬA | Đã map endpoint platforms/tags ở v1, không đổi route |
| `tests/CreatorFlow.Api.Tests/Projects/ProjectSettingsServiceTests.cs` | TẠO | Unit test platforms/tags v1 giữ nguyên pass |
| `tests/CreatorFlow.Api.Tests/Services/ProjectMembersServiceTests.cs` | SỬA | Cập nhật `ListMembers_IsOwnerOnly...` nếu duyệt mở quyền đọc; giữ test 403 ghi và 401/404 |
| `tests/CreatorFlow.Api.Tests/Api/ProjectRoutingTests.cs` | SỬA | Cập nhật assert GET `/members` tại dòng 62 nếu duyệt mở quyền đọc |
| `tests/CreatorFlow.IntegrationTests/Shared/ProjectSettingsContractTests.cs` | TẠO | Test contract và đủ key VI/EN cho cả v1 lẫn key mới v2 |
| `tests/CreatorFlow.IntegrationTests/ApiClients/ProjectShellTests.cs` | SỬA | Test điều hướng inline 6 tab, không mở popup, cache/chuyển tab nhanh/chuyển dự án |
| `tests/CreatorFlow.IntegrationTests/Shared/LocalizedScreenTests.cs` | CHỈ ĐỌC | Giữ nguyên test; wrapper giữ forward `AddMember`/`ApplyMonochromeEditorialLayout` và 1 ComboBox/ListView nên không phải sửa assert |

## 4. Vận hành và quyết định
- **Mô hình tab thống nhất**:
  - Mở rộng `ProjectSettingsTabKind` thành 6 giá trị `{ Manage, Members, Invitations, Roles, Platforms, Tags }` (hoặc enum tương đương tại cùng file, dùng nhất quán 1 kiểu). `activeSettingsTab` khởi tạo là `Manage` (không còn quy ước `null` = Manage gây nhánh đặc biệt rồi rạc).
  - Một dictionary `tabEntries` ánh xạ đủ 6 `SettingsTabItem`; một dictionary `tabContents` ánh xạ 5 panel nội dung non-Manage (`ProjectSettingsTabContent` cho Roles/Platforms/Tags và 2 panel mới cho Members/Invitations) theo interface/base chung (ví dụ `IProjectSettingsTabPanel` có `LoadAsync(ProjectRole role, long projectId, CancellationToken token)`, `PreferredHeight(int width)`, `ApplyLayout()` và event `MessageRequested`).
  - Mọi click tab và nút `Đổi vai trò` đều gọi `SelectSettingsTab(kind)`. `SelectSettingsTab` cập nhật `Selected` cho cả 6 item trong một vòng lặp, ẩn/hiện 3 card + Danger Zone khi `kind == Manage`, ẩn các panel non-Manage không active và bố trí panel active tại cùng `bodyTop`/`contentW`. Bỏ `LeaveSettingsTabs()` và nhánh click phát `MembersRequested`/`InvitationRequested` của tab bar; giữ `Selected` chỉ nằm trong tab bar (xóa cập nhật `Selected` rồi rạc trong `ShowManageTab`/`LeaveSettingsTabs` cũ).
  - `SetBusy` không còn đặt `memberEntry.Enabled = owner` / `invitationEntry.Enabled = owner` và không đổi nhãn sang `MembersOwnerOnly`/`InvitationsOwnerOnly`. Cả 6 tab luôn `Clickable = true`, text theo `Ui.T` chuẩn VI/EN (`Quản lý dự án`, `Thành viên`, `Lời mời`, `Vai trò và quyền`, `Nền tảng`, `Thẻ`), bỏ tooltip `Chưa khả dụng` của tab `Lời mời`. Không chặn chuyển tab chỉ vì một panel nội dung đang load; chỉ giữ ràng buộc `uncertainTarget` hiện có đối với thao tác nguy hiểm của Manage.
  - Sự kiện `MembersRequested`/`InvitationRequested` trên `ProjectSettingsControl`: giữ khai báo để không phá tương thích mã ngoài nhưng tab bar không phát nữa; `BoardForm.Projects.cs` bỏ subscribe chúng thành mở popup. `BoardForm` giữ nguyên `OpenProjectSettings()` cho nhánh `BoardForm.cs:227` (`projects is null`).

- **Vòng đời panel, cache và chuyển tab nhanh**:
  - Tạo mỗi panel nội dung đúng 1 lần trong constructor `ProjectSettingsControl`, thêm vào `Controls` với `Visible = false`, subscribe event 1 lần; dispose cùng control cha. Không new panel mới mỗi lần chuyển tab.
  - Mỗi panel lưu stamp `(projectId, role, loadedOnce, dirty)`. Khi `SelectSettingsTab(kind)` được gọi: nếu panel đã `loadedOnce` cho đúng `(projectId, role)` hiện tại và không `dirty` thì chỉ hiển thị lại + `ApplyLayout`, **không** gọi API. Nếu chưa tải hoặc `dirty` thì gọi `LoadAsync`.
  - Mỗi lần load của một panel tạo linked CTS mới và cancel/dispose CTS load trước của chính panel đó. Sau `await`, trước khi đổi `rows`/trạng thái/banner phải kiểm `!IsDisposed`, token chưa cancel, `projectId` truyền vào còn trùng field `projectId` hiện tại và `projects.Context.Generation` chưa đổi (với thông báo lỗi global ở `ProjectSettingsControl` kiểm thêm `activeSettingsTab == kind`).
  - Banner `message` dùng chung trên trang: chỉ set từ tab/panel hiện đang active (hoặc kết quả mutation của tab vẫn active và cùng project); xóa banner lỗi của tab cũ khi chuyển tab.

- **Chuyển dự án và thay đổi quyền**:
  - `ContextChanged` (đã có ở `ProjectSettingsControl.cs:719`): trước khi `LoadProjectAsync()` mới, cancel toàn bộ CTS load/mutate đang chạy của các panel, reset stamp cache và gọi `ClearContent()` (xóa row/panel dữ liệu cũ) trên mọi panel non-Manage để không hiện thành viên/tag/lời mời của Project A cho Project B. Sau khi `LoadProjectAsync` xong (trong `finally` khi `Valid()`), nếu `activeSettingsTab` không phải `Manage` thì load tab đang active cho Project mới (giữ tab đang xem, không bắt buộc reset về Manage).
  - Sau mutation đổi vai trò/gỡ thành viên: tái sử dụng flow `RevalidateAsync` → kiểm context → load lại danh sách thành viên. Nếu `projects.Context.Current.Role` của chính người dùng hiện tại thay đổi (hoặc mất membership): cập nhật `isOwner`/`canManage` của panel hiện tại và các tab Nền tảng/Thẻ/Vai trò ngay lập tức (đánh `dirty`/reload nếu cần) thay vì `Close()` Form. Nếu API trả 404/403 cho biết không còn quyền truy cập Project thì phát `ProjectUnavailable` như flow hiện có.

- **Trạng thái chung và animation nhẹ**:
  - Quy ước trạng thái bên trong mỗi panel non-Manage: `Loading` (hiện dòng/nhãn đang tải hoặc skeleton hiện có, disable thao tác chính), `Error` (hiện text `Ui.Error(error)` hoặc lý do không sẵn sàng + nút/liên kết Làm mới gọi lại `LoadAsync` với bypass cache), `Empty` (dùng key trống sẵn có: `NoActiveMembers`, `SettingsTagEmpty`, `SettingsPlatformsEmpty`, danh sách lời mời rỗng), `Success` (thông báo thành công qua `StatusBanner`/message nội panel, không chặn thao tác tiếp theo), `NoPermission`/`Unavailable` (thông báo lý do rõ ràng bằng VI/EN).
  - Không làm animation toàn trang/tab bar. Khi đổi panel inline: `SuspendLayout()` → đổi `Visible`/bounds → `ResumeLayout(true)`, double-buffer sẵn có, giữ `PreferredHeight` ổn định để không giật chiều cao. Nếu thêm fade nhẹ thì chỉ fade nội dung panel active trong thời gian ngắn (~100–120ms) bằng **một** `Timer` dùng lại, dừng timer cũ ngay khi chuyển tab liên tục và dispose timer cùng control; nếu quan sát thấy nháy trong kiểm thử thì giữ chuyển `Visible` trực tiếp với double-buffer (đơn giản, ưu tiên không giật).

## 5. Quy ước riêng
- Bố cục 6 tab theo hình minh họa người dùng gửi, nhưng bám style `UITheme` và component hiện có (`SectionCard`/card bo góc kiểu `ProjectSettingsTabContent`, `SettingsActionButton`, `UITheme.Font*`, `Neutral*`) — không copy màu nền đen của mockup.
- `ProjectMembersPanel` và `ProjectInvitationsPanel` là `UserControl` (không nhúng `Form` làm control con). Logic load/mutate/revalidate/busy/message được tách vào panel; Dialog wrapper chỉ tạo panel, đặt Dock và ánh xạ nút Đóng/thu nhỏ layout dialog + truyền projectId cố định. Wrapper không tự chạy `Load` song song với panel (chỉ wrapper hoặc host inline gọi `LoadAsync` một nơi, tránh gọi GET 2 lần).
- Trong lúc triển khai chưa tự chạy build/test/ứng dụng nếu chưa có xác nhận của người dùng theo `post-change-test-workflow` trong `AGENTS.md`. Không tự commit, tạo branch, apply migration hoặc chạy SQL lên DB.

## 6. Công việc

### TASK-01: Bật và chuyển nội dung 3 tab trong ProjectSettingsControl
- Trạng thái: done
- File: `src/CreatorFlow/Controls/ProjectSettingsControl.cs`

- [x] Đổi 3 tab `Vai trò & quyền`, `Nền tảng`, `Tags` từ `Hint = Unavailable` sang `Clickable = true`, bỏ tooltip `Chưa khả dụng`.
- [x] Thêm trạng thái tab nội bộ, ẩn/hiện `currentCard/activeCard/archivedCard/danger` khi tab khác `Quản lý dự án` và gọi `RequestLayout()`; giữ nguyên `tabBar`/`ArrangeItems`.
- [x] Giữ nguyên hai event `MembersRequested` và `InvitationRequested`; không đổi `DangerCard`.

Nghiệm thu: bấm lần lượt 6 tab, tab được chọn tô đen, nội dung đúng tab, quay lại `Quản lý dự án` hiện đủ 3 card + Danger Zone; không lệch layout ở 100%/150% DPI.

### TASK-02: Triển khai tab Vai trò và quyền
- Trạng thái: done
- File: `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`
- Phụ thuộc: TASK-01

- [x] Vẽ bảng ma trận 3 cột OWNER/MANAGER/CREATOR với các quyền theo `docs/ux-ui/CreatorFlow_UX.md` §9 và bất biến AGENTS.md (System Admin tách khỏi Project role; Owner có membership OWNER).
- [x] Nút `Đổi vai trò` chỉ bật khi `projects.Context.Current.Role == Owner`, gọi `MembersRequested` để mở `ProjectMembersDialog` (không tự gọi API đổi vai trò từ tab này).

Nghiệm thu: đăng nhập OWNER thấy nút bật và mở được `ProjectMembersDialog`; MANAGER/CREATOR thấy ma trận (read-only), không có nút ghi; không thêm rule quyền mới ở UI.

*(Ghi chú lịch sử: mô tả `OpenProjectMembers()` ở TASK-02 là hành vi v1 đã làm; v2 tại TASK-07 thay hành vi này thành chuyển tab inline theo lệnh chốt mới.)*

### TASK-03: Triển khai tab Nền tảng (có migration chờ duyệt)
- Trạng thái: done
- File: `database/11_project_platforms.sql`, `deploy/database/schema-manifest.md`, `src/CreatorFlow.Contracts/Projects/ProjectSettingsContracts.cs`, `src/CreatorFlow.Api/Repositories/Projects/IProjectSettingsRepository.cs`, `src/CreatorFlow.Api/Repositories/Projects/ProjectSettingsRepository.cs`, `src/CreatorFlow.Api/Services/Projects/ProjectSettingsService.cs`, `src/CreatorFlow.Api/Program.cs`, `src/CreatorFlow.Api/Endpoints/ProjectEndpoints.cs`, `src/CreatorFlow/Services/ProjectApiFacade.cs`, `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`, `tests/CreatorFlow.Api.Tests/Projects/ProjectSettingsServiceTests.cs`
- Phụ thuộc: TASK-01
- Lý do: `platforms` hiện global, cần bảng liên kết theo Project để checkbox có nghĩa; script chỉ tạo, không tự apply.

- [x] Tạo `11_project_platforms.sql`: `project_platforms(project_id, platform_id)` PK, FK phù hợp, backfill mọi platform `is_active = true` cho project hiện tại; cập nhật manifest.
- [x] Contracts + endpoint `GET/PUT /api/projects/{id}/platforms`; Service kiểm membership, chỉ OWNER/MANAGER được ghi, validate danh sách `platformId` thuộc catalog active; Repository parameterized + transaction thay toàn bộ tập bật.
- [x] `ProjectApiFacade` thêm `GetPlatformsAsync` / `UpdatePlatformsAsync`; UI checkbox TikTok/YouTube/Facebook/Instagram theo `UITheme`, CREATOR read-only.
- [x] Unit test fake repository: OWNER/MANAGER ghi OK, CREATOR → 403, platformId lạ → 400.

Nghiệm thu: script migration được operator duyệt/apply trên DB được phép; bật/tắt platform rồi reload vẫn giữ; CREATOR gọi PUT trực tiếp vẫn 403. **Chưa apply migration thì tab chỉ báo trạng thái chưa sẵn sàng, không giả vờ thành công.**

### TASK-04: Triển khai tab Thẻ (Tag dùng chung của Project)
- Trạng thái: done
- File: `src/CreatorFlow.Contracts/Projects/ProjectSettingsContracts.cs`, `src/CreatorFlow.Api/Repositories/Projects/IProjectSettingsRepository.cs`, `src/CreatorFlow.Api/Repositories/Projects/ProjectSettingsRepository.cs`, `src/CreatorFlow.Api/Services/Projects/ProjectSettingsService.cs`, `src/CreatorFlow.Api/Program.cs`, `src/CreatorFlow.Api/Endpoints/ProjectEndpoints.cs`, `src/CreatorFlow/Services/ProjectApiFacade.cs`, `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`, `tests/CreatorFlow.Api.Tests/Projects/ProjectSettingsServiceTests.cs`
- Phụ thuộc: TASK-01

- [x] Dùng bảng `tags(project_id, name)` có sẵn (`01_schema.sql:172-177`), **không tạo migration mới**; contracts `ProjectTagItem(tagId, name)` + request tạo/đổi tên.
- [x] Endpoint `GET/POST /api/projects/{id}/tags`, `PUT/DELETE /api/projects/{id}/tags/{tagId:long}`; Service kiểm membership, OWNER/MANAGER ghi, CREATOR chỉ đọc; validate `1..80` ký tự sau trim, trùng tên `UNIQUE(project_id,name)` → `409`, tag thuộc project khác → `404`; cập nhật/đổi tên không làm vỡ liên kết `content_tags`/`idea_tags`.
- [x] `ProjectApiFacade` thêm `GetTagsAsync`, `CreateTagAsync`, `RenameTagAsync`, `DeleteTagAsync`; UI danh sách tag + ô thêm + đổi tên + nút xóa có hộp thoại xác nhận (cảnh báo cascade); CREATOR read-only.
- [x] Unit test fake repository: tạo/đổi tên/xóa OK, trùng tên 409, tên rỗng 400, CREATOR ghi 403, tag project khác 404.

Nghiệm thu: tạo tag trong Settings xuất hiện ở bộ lọc Tag của Idea/Content cùng Project; đổi tên giữ nguyên gắn kết; xóa có xác nhận và không lỗi FK; i18n VI/EN đủ.

### TASK-05: Kiểm chứng tổng i18n, build và hồi quy
- Trạng thái: done
- File: `tests/CreatorFlow.IntegrationTests/Shared/ProjectSettingsContractTests.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`
- Phụ thuộc: TASK-02, TASK-03, TASK-04

- [x] Bổ sung test contract/i18n đảm bảo mọi key mới có cả VI và EN, không hardcode text hiển thị trong control.
- [x] Chạy `dotnet build CreatorFlow.slnx` và hai bộ test theo filter CI trong `.github/workflows/ci.yml`.
- [x] Kiểm tay lần lượt 6 tab ở role OWNER và CREATOR trên môi trường được phép; ghi rõ phần chạy được / phần bị chặn do migration chưa apply.

Nghiệm thu: build + test pass, VI/EN chuyển ngôn ngữ không sót key, không hồi quy 2 tab cũ và Danger Zone; báo trung thực phần chưa kiểm chứng trên DB thật.

### TASK-06: Thống nhất cơ chế chọn 6 tab và vùng nội dung inline trong ProjectSettingsControl
- Trạng thái: done
- File: `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Controls/ProjectSettingsTabContent.cs`, `src/CreatorFlow/Controls/ProjectSettingsCardPanel.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`
- Phụ thuộc: TASK-05

- [x] Đưa 6 tab về một enum (`Manage`, `Members`, `Invitations`, `Roles`, `Platforms`, `Tags`) và một `tabEntries` dictionary duy nhất; `activeSettingsTab` mặc định `Manage`, gộp `ShowManageTab`/`LeaveSettingsTabs`/`SelectSettingsTab` thành một luồng `SelectSettingsTab(kind)` cập nhật `Selected` tập trung.
- [x] Gom 5 panel non-Manage vào một collection theo interface/base chung (tạm thời có thể dùng adapter placeholder nhẹ cho Members/Invitations để TASK-06 build độc lập, sau đó TASK-07/08 thay bằng panel thật); `ArrangePage` dùng chung một nhánh bố trí panel active và quay lại đủ 3 card + `DangerCard` khi `Manage`. Giữ nguyên `SettingsTabBar`/`ArrangeItems` và cơ chế 3 card hiện tại.
- [x] Sửa `SetBusy`: bỏ `Enabled = owner` và nhãn `MembersOwnerOnly`/`InvitationsOwnerOnly` trên `memberEntry`/`invitationEntry`; bỏ `Hint`/`ToolTip` `Chưa khả dụng` của tab `Lời mời`; mọi tab `Clickable = true` và `Enabled` theo điều kiện trạng thái trang không phụ thuộc role Owner.
- [x] Tạo panel nội dung đúng 1 lần, subscribe event 1 lần; thêm stamp cache `(projectId, role)` + cờ `dirty` để bấm lại tab đã tải không gọi lại API (chỉ `PreferredHeight`/`ApplyLayout`), bỏ gọi `LoadSettingsTabAsync` bắt buộc mỗi lần bấm. Giữ nút Làm mới (`header.ReloadRequested`) invalidate cache rồi tải lại.
- [x] Thêm helper kiểm tính hợp lệ sau `await` (`projectId` + `projects.Context.Generation` + token + `activeSettingsTab` cho banner chung); trong `ContextChanged` hủy load đang chạy, clear dữ liệu/stamp các panel trước khi `LoadProjectAsync` và tải lại đúng tab active cho dự án mới.
- [x] Chuyển đổi vùng nội dung trong `SuspendLayout`/`ResumeLayout` (hoặc fade ≤120ms một `Timer` duy nhất trên panel active, hủy timer khi chuyển nhanh) không animate header/tabBar.

Nghiệm thu: bấm tuần tự và bấm nhanh 6 tab luôn chỉ 1 `Selected`, không mở Form dialog, non-owner bấm được cả 6 tab, `Quản lý dự án` quay lại hiện đủ 3 card + Danger Zone, quay lại tab đã tải không phát thêm request GET mới.

### TASK-07: Tách ProjectMembersPanel inline và chuyển ProjectMembersDialog thành wrapper
- Trạng thái: done
- File: `src/CreatorFlow/Controls/ProjectMembersPanel.cs`, `src/CreatorFlow/Forms/ProjectSettings/ProjectMembersDialog.cs`, `src/CreatorFlow/Forms/ProjectSettings/ProjectMembersDialog.Designer.cs`, `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Controls/ProjectSettingsTabContent.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`
- Phụ thuộc: TASK-06

- [x] Tạo `ProjectMembersPanel` (`UserControl`) chuyển logic `LoadMembersAsync`, `AddMember`, `ChangeRoleAsync`, `RemoveMemberAsync`, `MutateAsync` và rule `lastOwner` từ `ProjectMembersDialog` sang; giao diện theo card header + intro + danh sách member đồng bộ `ProjectSettingsTabContent`, dùng `Ui.Observe` cho text VI/EN. `LoadAsync(role, projectId, token)` hủy CTS cũ, xóa row cũ và không giữ `projectId` cố định suốt vòng đời.
- [x] Phân biệt xem/sửa trên panel: OWNER thấy combo vai trò/nút đổi/gỡ (có confirm `MessageBox` khi gỡ); non-owner chỉ xem danh sách nếu GET thành công (ẩn/disable control ghi, hiện hint read-only `OnlyTheOwnerCanManageProjectMembers` hoặc key read-only mới); nếu GET bị 403 thì hiện trạng thái `NoPermission` rõ ràng trong tab thay vì lỗi chung chung; nếu danh sách rỗng hiện `NoActiveMembers`; lỗi mạng/5xx hiện `Error` kèm nút Làm mới.
- [x] Thêm cờ `mutating` chặn gửi lại khi đang đổi vai trò/gỡ thành viên (kiểm ngay đầu hàm + `SetBusy` disable control). Sau `MutateAsync` gọi `RevalidateAsync`: nếu chính user hiện tại hết role OWNER thì cập nhật `canEdit` và reload read-only, **không** gọi `Close()`; nếu mất quyền vào Project thì báo lên host để phát `ProjectUnavailable`.
- [x] Đổi `ProjectMembersDialog` thành wrapper mỏng chứa `ProjectMembersPanel` (gọi `LoadAsync` đúng 1 lần trong `Shown` với CTS `lifetime` của dialog, nút `close` đóng dialog, nút `reload` gọi lại panel với force reload); giữ các private method forward `AddMember`/`ApplyMonochromeEditorialLayout` hoặc cập nhật `LocalizedScreenTests` gọi trực tiếp panel sao cho 2 test `MemberRemoval_FitsCaptionAndPreservesLastOwnerProtection` và `MembersAndInvitations_UseLocalizedDatesAndRoles` pass đúng ý nghĩa.
- [x] Nút ở tab Vai trò (`ChangeRoleRequested` trong `ProjectSettingsControl`) đổi handler thành `SelectSettingsTab(ProjectSettingsTabKind.Members)` (không phát `MembersRequested` nữa). Chỉ OWNER mới thấy nút `ChangeRole` (`Đổi vai trò`); non-owner thấy nút `ViewMembers` (`Xem thành viên`, key mới VI/EN). Cả hai cùng chuyển sang tab Thành viên inline (giữ kích thước button token như test hiện có); non-owner tới tab Thành viên chỉ có quyền xem theo rule trên.

Nghiệm thu: bấm Thành viên hiện panel inline trong cùng vùng dưới tab bar (không popup); nút Đổi vai trò ở tab Vai trò chuyển tab Thành viên và tab Thành viên được `Selected`; OWNER đổi vai trò/gỡ có xác nhận, chống double-click gửi 2 lần và cập nhật quyền ngay sau khi thành công; non-owner không có nút ghi bật; legacy dialog wrapper vẫn mở và dùng được.

### TASK-08: Tách ProjectInvitationsPanel inline và chuyển InviteMemberDialog thành wrapper
- Trạng thái: done
- File: `src/CreatorFlow/Controls/ProjectInvitationsPanel.cs`, `src/CreatorFlow/Forms/ProjectSettings/InviteMemberDialog.cs`, `src/CreatorFlow/Forms/ProjectSettings/InviteMemberDialog.Designer.cs`, `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Forms/Board/BoardForm.Projects.cs`, `src/CreatorFlow/Resources/Strings.resx`, `src/CreatorFlow/Resources/Strings.en-US.resx`
- Phụ thuộc: TASK-06

- [x] Tạo `ProjectInvitationsPanel` (`UserControl`) chuyển logic `LoadInvitationsAsync`, validate email nhanh, `btnInvite_Click` (parse role `Creator`/`Manager`, gọi `IInvitationBackend`, xử lý lỗi API giữ nguyên văn và `_canInvite`), `SetBusy` và danh sách lời mời kèm `StatusText`/ngày hết hạn localized từ `InviteMemberDialog`. Form gửi gồm Email, combo Vai trò (Creator/Manager), nút Gửi lời mời và khu vực Lời mời đã gửi theo mockup; bố cục co giãn theo `contentW` thay vì `innerW = 544` cố định.
- [x] Chống gửi trùng bằng cờ `busy` kiểm ngay đầu handler + disable input/nút gửi trong lúc gọi service; sau gửi thành công làm mới danh sách lời mời và báo thành công; hủy task khi đổi `projectId` hoặc dispose panel (không ghi kết quả lời mời của dự án A vào dự án B). Dùng `Task.Run`/pattern async hiện có của dialog, không chặn UI thread.
- [x] Ba trạng thái hiển thị khi tab `Lời mời` luôn clickable:
  1. `role == Owner` và `_invitationService != null`: bật form + load `GetInvitations` khi cần; lỗi API hiện message rõ trong panel.
  2. `role != Owner`: không gọi GET chắc chắn 403; hiện thông báo rõ chỉ Owner được xem/gửi lời mời của Project (key mới VI/EN), khóa form gửi; tab vẫn hiển thị đầy đủ khung tiêu đề.
  3. `_invitationService == null` (backend không khả dụng/offline): tab vẫn hiển thị, hiện lý do dịch vụ lời mời chưa sẵn sàng/kết nối (key `Offline` hoặc key mới rõ nghĩa), khóa form gửi.
- [x] Đổi `InviteMemberDialog` thành wrapper mỏng host `ProjectInvitationsPanel` (giữ constructor `(IInvitationBackend service, long projectId, string projectName)` và constructor Designer không tham số, giữ `Shown` load đúng 1 lần và `btnClose` đóng Form). `ProjectSettingsControl` nhận thêm tham số optional cuối constructor `IInvitationBackend? invitationBackend = null` (giữ tương thích các lệnh `new ProjectSettingsControl(projects)` và `new ProjectSettingsControl(projects, bool)` trong test); `BoardForm.ShowProjectSettingsAsync` truyền `_invitationService` và bỏ subscribe `MembersRequested`/`InvitationRequested` mở popup. Không đụng `BoardForm.OpenProjectSettings()` cho nhánh legacy `BoardForm.cs:227`.

Nghiệm thu: tab Lời mời hiển thị inline cả 3 trường hợp Owner/non-owner/không backend với lý do rõ ràng VI/EN; gửi lời mời hợp lệ tới đúng Project và không gửi lặp khi bấm đúp; dialog `InviteMemberDialog` từ luồng legacy vẫn mở và hoạt động như cũ.

### TASK-09: Mở quyền đọc danh sách thành viên cho member active tại Backend (theo duyệt mục 8)
- Trạng thái: done
- File: `src/CreatorFlow.Api/Services/Projects/ProjectMembersService.cs`, `tests/CreatorFlow.Api.Tests/Services/ProjectMembersServiceTests.cs`, `tests/CreatorFlow.Api.Tests/Api/ProjectRoutingTests.cs`
- Phụ thuộc: TASK-07
- Lý do: Người dùng đã duyệt Phương án 1 (mở quyền đọc cho member active, giữ quyền ghi và lời mời OWNER-only).

- [x] Trong `ProjectMembersService.ListAsync` bỏ `Owner(members.ActorRole)` (SQL `ListMembersAsync` đã chỉ trả row khi `actor.is_active` là member và trả `null` khi non-member → vẫn `404 project_not_found` cho non-member, `401` khi chưa đăng nhập). Tuyệt đối không đổi `Owner(project.Role)`/`Owner(members.ActorRole)` trong `UpdateRoleAsync` và `RemoveAsync`.
- [x] Cập nhật `ProjectMembersServiceTests`: đổi `ListMembers_IsOwnerOnlyAndReturnsActiveProjectMembers` thành kiểm OWNER/MANAGER/CREATOR active đều đọc 200 và chỉ thấy member active, non-member 404, chưa login 401; bổ sung assert MANAGER và CREATOR gọi `UpdateRoleAsync`/`RemoveAsync` đều 403; thêm ca System Admin (`IsSystemAdmin = true`) không có membership active vẫn nhận 404 ở `ListAsync` và System Admin role MANAGER/CREATOR không được nâng quyền ghi.
- [x] Cập nhật `ProjectRoutingTests` dòng 62: CREATOR `GET /api/projects/8/members` kỳ vọng 200 thay vì 403, giữ assert 403 cho `DELETE` và các endpoint ghi khác; kiểm không còn test CI nào khác giả định GET `/members` Owner-only.

Nghiệm thu: test Service và routing pass; MANAGER/CREATOR active đọc danh sách 200, non-member 404, mọi thao tác ghi của non-owner vẫn 403. Nếu bị `skipped` thì UI nhận 403 và hiện đúng trạng thái `NoPermission` đã làm ở TASK-07.

### TASK-10: Đồng bộ chống double-submit, cache invalidation sau mutation và trạng thái tải/lỗi trên các tab nội dung
- Trạng thái: done
- File: `src/CreatorFlow/Controls/ProjectSettingsControl.cs`, `src/CreatorFlow/Controls/ProjectSettingsTabContent.cs`, `src/CreatorFlow/ApiClients/ApiClient.Auth.cs`, `src/CreatorFlow.Api/Services/Projects/ProjectSettingsService.cs`, `tests/CreatorFlow.Api.Tests/Projects/ProjectSettingsServiceTests.cs`
- Phụ thuộc: TASK-07, TASK-08

- [x] Trong `ProjectSettingsTabContent`, thêm cờ `mutating` chặn double-submit cho tạo/đổi tên/xóa tag (hiện `CreateTagAsync` chỉ disable `input`, `addButton` vẫn bấm được; `RenameTagAsync`/`DeleteTagAsync` chưa khóa lặp) và giữ cơ chế disable nút/box khi lưu platform. Trong `finally` chỉ bật lại control nếu panel chưa bị hủy load mới (kiểm token/version của lần load hiện tại, tránh lần load cũ bật control cho lần load mới).
- [x] Bổ sung kiểm `projectId` field và `projects.Context.Generation` trước khi `ReloadTagsAsync` và trước khi bắn `MessageRequested` sau mutation; khi chuyển Project, `LoadAsync` reset `platformsDirty` và không giữ `parentToken` cũ đã cancel để reload tag thành công.
- [x] Thêm trạng thái `Loading` hiển thị rõ (nhãn/skeleton đang tải trước khi GET xong) cho `Platforms` và `Tags` thay vì chỉ hiện intro rồi chờ im lặng; lỗi `Error` có hành động Làm mới (`SelectSettingsTab(kind, forceReload: true)` hoặc `ReloadActiveTabAsync`) không xóa mất nhãn lỗi gốc; thêm helper phân loại lỗi dùng chung trong settings: 403 (`Forbidden`) → trạng thái không có quyền; `Code == "schema_not_ready"` (kèm catch `PostgresErrorCodes.UndefinedTable`/`UndefinedColumn` ở `ProjectSettingsService.Execute` trả 503 code `schema_not_ready`) → `SettingsPlatformNotReady` (schema chưa sẵn sàng); `404` + `Code == "project_not_found"` → `SettingsProjectNotFound` (project không tồn tại/mất quyền); `404` + `Code == "http_error"` (route không tồn tại, không có business code) → `SettingsApiNotDeployed` (API chưa deploy); các lỗi khác → `Ui.Error(error)`. Thêm `"tag_exists"` và `"schema_not_ready"` vào `allowed` codes tại `ApiClient.Auth.cs` để client giữ được đúng business code.
- [x] Khi role của `projects.Context.Current` thay đổi sau `ContextChanged`/`RevalidateAsync`, mở lại hoặc refresh tab đang active với role mới để `isOwner`/`canManage` của Roles/Platforms/Tags cập nhật ngay, không đợi đóng mở Settings; invalidate stamp cache của các tab phụ thuộc quyền ghi khi role thay đổi.

Nghiệm thu: bấm đúp Thêm tag/Đổi tên/Xóa tag/Lưu nền tảng không gửi request lặp; lỗi lưu platform giữ `platformsDirty` để Lưu lại; lỗi tải tab hiện trạng thái lỗi + Làm mới hoạt động; đổi quyền xong các tab đổi trạng thái read-only/write ngay trong phiên cài đặt đang mở.

### TASK-11: Bổ sung test 6 tab, phân quyền, chuyển dự án/tab nhanh, lỗi backend và VI/EN
- Trạng thái: done
- File: `tests/CreatorFlow.IntegrationTests/ApiClients/ProjectShellTests.cs`, `tests/CreatorFlow.IntegrationTests/Shared/ProjectSettingsContractTests.cs`
- Phụ thuộc: TASK-07, TASK-08, TASK-09, TASK-10

- [x] Mở rộng/viết test STA (VI/EN) thay thế bổ sung `SettingsTabs_RolesPlatformsAndTags_AreClickableAndShowLocalizedContent`: lần lượt click cả 6 tab (kể cả non-owner MANAGER/CREATOR với `IInvitationBackend` fake/null) assert đúng 1 `Selected`, 3 card Manage ẩn khi ở tab khác và hiện lại đủ kèm Danger Zone đúng role Owner, không tạo/show `Form` dialog mới, panel active tương ứng đúng loại và kích thước hợp lệ.
- [x] Test ở tab Vai trò: OWNER thấy nút `Đổi vai trò` và non-owner thấy nút `Xem thành viên` (không thấy nút `Đổi vai trò`); click nút đó chuyển sang tab Thành viên (`Members` selected, panel thành viên visible) và không mở `ProjectMembersDialog`. Bổ sung test phân loại lỗi: 403 → không quyền, `schema_not_ready` → schema chưa sẵn sàng, `404`+`project_not_found` → project không tồn tại, `404`+`http_error` → API chưa deploy.
- [x] Test non-owner trên tab Thành viên (khi GET trả 200 hoặc 403 tùy quyết định TASK-09) và tab Lời mời (`_invitationService == null` và non-owner): tab `Enabled`/clickable, không có nút ghi bật, hiện đúng thông báo lý do localized VI/EN.
- [x] Test async race bằng fake `ProjectApiFacade`/handler hoặc fake `IInvitationBackend` chậm có kiểm soát: (a) chuyển tab A → B liên tục khi A còn chậm thì kết quả A trả về muộn không ghi đè lên B và không set banner lỗi lên B; (b) đổi `projects.Context` sang Project B trong lúc tab Members/Invitations của Project A đang load thì dữ liệu của A không xuất hiện trong panel của B; (c) quay lại tab đã tải cùng `(ProjectId, Role)` không tăng số lần gọi API.
- [x] Test chống double-submit gửi lời mời/đổi vai trò/gỡ thành viên (2 click liên tiếp chỉ tạo 1 lệnh gọi service) và test `ProjectSettingsContractTests` kiểm mọi key i18n mới tồn tại ở cả `Strings.resx` và `Strings.en-US.resx`, không còn tham chiếu nhãn `MembersOwnerOnly`/`InvitationsOwnerOnly` trên tab.
- [x] Sau khi người dùng đồng ý theo `post-change-test-workflow`, chạy `dotnet build CreatorFlow.slnx` và 2 lệnh `dotnet test` với filter CI tại `.github/workflows/ci.yml` (API không DB và Integration không DB/ApiLive), ghi kết quả thật vào mục 7.

Nghiệm thu: build 0 error; hai bộ test CI filter pass không skipped/inconclusive mới; các ca 6 tab, non-owner, legacy dialog, chuyển dự án/tab nhanh, backend lời mời null và VI/EN đều có bằng chứng pass; phần runtime DB thật chưa kiểm ghi rõ `not_run`.

## 7. Kiểm thử và xác minh
| Kiểm tra | Kỳ vọng | Trạng thái | Bằng chứng |
|---|---|---|---|
| `dotnet build CreatorFlow.slnx` (v1 trước v4) | 0 error | passed | Kết quả v1: 3 warning NU1903 có sẵn, 0 error |
| Test `CreatorFlow.Api.Tests` filter CI (v1 trước v4) | Pass | passed | 530/530 ở checkpoint v3 (chưa chạy lại cho v4) |
| Test `CreatorFlow.IntegrationTests` filter CI (v1 trước v4) | Pass, đủ key VI/EN | passed | 556/556 ở checkpoint v3 (chưa chạy lại cho v4) |
| `node check-plan.mjs docs/tasks/project-settings-tabs/plan.md` | Cấu trúc plan v4 hợp lệ, 0 error | passed | Đã chạy kiểm cú pháp khi cập nhật plan v4 |
| Build + test CI sau khi triển khai TASK-06..11 | 0 error, test pass, không skipped mới | passed | Sau khi sửa BUG-1/BUG-2 (`bug-report.md`): `dotnet build CreatorFlow.slnx --configuration Release` = 0 error / 13 warning (toàn bộ warning có sẵn: NU1903, CS8602, CS0067, CS8524); API non-DB 530 passed / 0 failed / 0 skipped; Integration non-DB 567 passed / 0 failed / 0 skipped. Test BUG-2 chạy lặp 5 lần đều pass 2/2 mỗi lần. |
| Bấm 6 tab liên tục và bấm Đổi vai trò trong STA VI/EN (Owner & non-owner) | 1 tab selected, inline đúng nội dung, không mở popup, Manage giữ 3 card + Danger | passed | `SettingsTabs_NonOwner_CanViewAllTabs_WithoutOwnerControlsOrPopup`, `SettingsTabs_Owner_ChangeRoleAndViewMembers_NavigateInlineAndCacheAvoidsReload`, `SettingsTabs_RapidTabSwitching_KeepsSingleSelectedTabAndSingleVisiblePanel`, `Management_DangerZoneOnlyCurrentOwner_ArchivedRowsCannotSwitch` (6 DataRow), `LocalizedScreenTests` đều pass trong Integration 567/567 |
| Non-owner đọc danh sách thành viên (theo Phương án 1/TASK-09) và ghi role/remove bị chặn | GET 200 cho member active, 404 non-member; PUT/DELETE 403 cho non-owner | passed | Non-DB unit/routing: ProjectMembersServiceTests và ProjectRoutingTests pass trong 530 API test |
| Chuyển Project giữa chừng lúc Members/Invitations/Tags/Platforms đang load | Hủy/clear dữ liệu cũ, không ghi đè dữ liệu Project cũ sang mới | passed | `SettingsTabs_ProjectSwitch_CancelsAndDropsLateMemberResults` pass trong Integration 567/567 |
| Lời mời khi `IInvitationBackend` null hoặc non-owner | Tab vẫn bấm và hiện, thông báo rõ lý do VI/EN, form gửi khóa | passed | `SettingsTabs_Invitations_HandleOwnerBackendAndUnavailableStates_AndBlockDoubleSubmit` (VI/EN, chạy lặp 5 lần đều pass) và `SettingsTabs_NonOwner_CanViewAllTabs_WithoutOwnerControlsOrPopup` (VI/EN, non-owner không gọi `GetInvitations`) pass |
| Luồng legacy `OpenProjectSettings()` (`projects is null`) và `LocalizedScreenTests` | `InviteMemberDialog`/`ProjectMembersDialog` wrapper mở và dùng bình thường | passed | 2 test `LocalizedScreenTests` (`MemberRemoval_FitsCaptionAndPreservesLastOwnerProtection`, `MembersAndInvitations_UseLocalizedDatesAndRoles`) pass trong Integration 567/567 |
| Tạo/đổi tên/xóa tag rồi kiểm Idea/Content trên DB thật | Liên kết `content_tags`/`idea_tags` còn đúng | not_run | Từ v1: chưa apply migration/deploy API trên DB thật |
| Apply `11_project_platforms.sql` trên DB được duyệt rồi bật/tắt platform + reload | Trạng thái bật/tắt lưu bền | not_run | Chờ operator duyệt migration/DB (ngoài phạm vi tự thực hiện) |

## 8. Vướng mắc và sai lệch
1. Plan v4 đã được người dùng duyệt kèm Phương án 1 và các điều chỉnh bổ sung (đã cập nhật thành v5, `status: in_progress`). Cổng còn lại: phải xin phép người dùng trước khi chạy build/test theo `post-change-test-workflow`, và không tự apply migration/commit/deploy.
2. **Quyền đọc danh sách thành viên — ĐÃ CHỐT Phương án 1 kèm ràng buộc của người dùng**: OWNER/MANAGER/CREATOR có membership active đều xem được danh sách; chỉ OWNER đổi vai trò, gỡ thành viên, gửi và xem lịch sử lời mời; non-member/inactive không được đọc; System Admin không tự động vượt quyền Project role; DTO chỉ trả thông tin thành viên cần thiết; nút `Đổi vai trò` chỉ cho OWNER, non-owner dùng nút `Xem thành viên`; giữ bảo vệ Owner cuối cùng; cache xử lý khi đổi quyền/mất membership/đổi dự án; không coi cancel request client là đảm bảo backend chưa mutation. *(Bản ghi phương án cũ giữ tham khảo bên dưới.)* Phương án đã chọn là Phương án 1 — chi tiết phương án cũ (tham khảo): — code đã xác minh `ProjectMembersService.ListAsync` đang Owner-only và 2 test `ProjectMembersServiceTests`/`ProjectRoutingTests` đang assert 403 cho non-owner:
   - **Phương án 1 (khuyến nghị để đúng chốt “tách quyền xem và quyền chỉnh sửa”)**: thực hiện TASK-09 — cho mọi member active (`OWNER`/`MANAGER`/`CREATOR`) đọc `GET /members` read-only; `PUT role`/`DELETE member` vẫn OWNER-only (403 nếu gọi trực tiếp). Hệ quả: thay đổi tối thiểu 1 rule quyền đọc ở backend và cập nhật 2 test nói trên. Đồng ý duyệt plan kèm phương án 1 = duyệt thay đổi quyền đọc này.
   - **Phương án 2 (không đổi nghiệp vụ backend)**: giữ `GET /members` OWNER-only; non-owner bấm tab `Thành viên` vẫn được (không disable tab) nhưng nhìn thấy trạng thái `NoPermission` (“Chỉ Owner được xem/quản lý danh sách thành viên”), chỉ OWNER mới xem được danh sách. Nếu chọn phương án 2, TASK-09 chuyển `skipped` kèm `Lý do` và các assert test liên quan giữ nguyên.
3. **Sai lệch tài liệu nhỏ trong plan cũ (không ảnh hưởng code)**: mục 8 v3 từng ghi nhận AGENTS.md trỏ style guide `docs/ui/...` trong khi file thực tế là `docs/ux-ui/creatorflow-ui-styleguide.html`; plan này dùng đúng đường dẫn thực. Mockup 1 vẽ 3 card dọc kiểu “Thông tin/Cấu hình/Quản lý dự án”, nhưng theo lệnh chốt ta **giữ nguyên** bố cục 3 card danh sách Project + Danger Zone đang có trên code, không dựng lại 3 card mới.
4. **Migration `11_project_platforms.sql` chưa apply** lên DB chung (từ v1): tab Nền tảng trên môi trường chưa apply vẫn hiện trạng thái chưa sẵn sàng; không tự apply.

## 9. Nhật ký checkpoint
- 2026-12-26 — Đã duyệt requirements/plan v1; triển khai đủ 5 task, build 0 error, 1086 test passed (530 API + 556 client/fixture). Chưa apply migration trên DB chung.
- 2026-12-26 — Vòng sửa UI theo test thực tế (v1): ẩn 3 card khi mở tab nội dung, tab Quản lý dự án bấm được để quay lại, xóa nền hover cũ, sửa RoleMatrix bị cắt dòng, nút Đổi vai trò/Lưu không kéo full width, bỏ hint sai vai trò với Owner, bật checkbox Nền tảng, giữ dirty khi lưu lỗi, reload tag dùng parent token, card nội dung co theo nội dung. Build + 530 API + 556 Integration pass (tại thời điểm v3).
- 2026-12-26T15:23:00+07:00 — Nhận lệnh chốt và 6 mockup của người dùng: thống nhất cơ chế điều hướng inline cả 6 tab, chuyển Thành viên/Lời mời thành panel inline + wrapper legacy, Đổi vai trò chuyển tab Thành viên, tách quyền xem/ghi. Rà soát code thật xác định GET `/members` đang Owner-only và `InviteMemberDialog` còn luồng legacy ở `BoardForm.cs:227`; cập nhật requirements và plan lên v4, chuyển về `planning` chờ duyệt (chưa sửa code v4).

- 2026-12-26T16:45:00+07:00 — Đã viết code triển khai TASK-06..11 theo plan v5: host 6 tab inline (`ProjectSettingsControl`), `IProjectSettingsTabPanel` + `ProjectSettingsCardPanel` + `ProjectSettingsErrorClassifier`, panel `ProjectMembersPanel`/`ProjectInvitationsPanel` + 2 wrapper Dialog mỏng, backend `ListAsync` mở cho member active (`ProjectMembersService`) và `schema_not_ready` (`ProjectSettingsService`), whitelist `ApiClient.Auth.cs`, key VI/EN mới và test `ProjectShellTests`/`ProjectSettingsContractTests`/`ProjectMembersServiceTests`/`ProjectRoutingTests`. `check-plan.mjs` 0 lỗi; CHƯA chạy build/test — đang dừng xin phép theo `post-change-test-workflow`.
- 2026-12-26T16:05:00+07:00 — Đã sửa BUG-1 (`ProjectInvitationsPanel` không dựng form trong constructor, thêm `EnsureOwnerFormForStandalone` cho wrapper `InviteMemberDialog`) và BUG-2 (harness `ProjectShellTests.RunSta` giữ `WindowsFormsSynchronizationContext` thủ công trên thread STA, tắt `AutoInstall` cục bộ, khôi phục trong `finally`, kèm probe kiểm `await` continuation chạy lại đúng STA; không sửa code sản phẩm cho BUG-2). Chạy lại đã được duyệt: build Release 0 error / 13 warning có sẵn; API non-DB 530/530 pass; Integration non-DB 567/567 pass; test BUG-2 lặp 5 lần đều pass 2/2. TASK-06..11 chuyển `done`; chi tiết ở `bug-report.md`. Chưa apply migration DB, chưa test DB/ApiLive, chưa kiểm tra trực quan app, chưa commit/branch/push/deploy.
## 10. Lịch sử thay đổi plan
- v2: đổi tên migration từ `09_project_platforms.sql` sang `11_project_platforms.sql` vì 09/10 đã tồn tại trên develop.
- v3: cập nhật tiến độ after-implementation và kết quả kiểm chứng v1.
- v4 (2026-12-26): theo lệnh chốt mới của người dùng sau 6 mockup, mở rộng từ 3 tab inline sang thống nhất cơ chế điều hướng cả 6 tab inline; giữ nguyên 3 card + Danger Zone của tab Quản lý dự án; bổ sung TASK-06..11 (panel Thành viên/Lời mời tái sử dụng logic qua wrapper Dialog, Đổi vai trò chuyển tab Thành viên, cache stamp tránh tải lại, an toàn async khi đổi tab/dự án/quyền, chống double-submit, trạng thái quyền/backend không khả dụng và test VI/EN/race). Đặt `status: planning`, `approved_at: null` vì phạm vi đổi đáng kể so với bản v3 đã duyệt; giữ nguyên kết quả và trạng thái `done` của TASK-01..05.
- v5 (2026-12-26): ghi nhận người dùng duyệt Phương án 1 kèm các điều chỉnh (non-owner xem danh sách thành viên nhưng chỉ Owner đổi vai trò/gỡ/gửi+xem lời mời; không bypass cho System Admin; nút `Đổi vai trò` chỉ Owner, non-owner dùng `Xem thành viên`; phân biệt chính xác lỗi API chưa deploy / schema chưa sẵn sàng / phân quyền / project không tồn tại; mutation không mặc định hủy theo tab-load và kết quả mơ hồ phải đối soát lại bằng GET; thêm TASK-09 vào phụ thuộc TASK-11; sửa 2 `.Designer.cs` cho wrapper và thêm `ApiClient.Auth.cs` vào danh sách file). Chuyển `status: in_progress`, ghi `approved_at` thật.
- v6 (2026-12-26): ghi nhận kết quả kiểm chứng thật sau sửa BUG-1/BUG-2 (build Release 0 error; API 530/530; Integration 567/567; BUG-2 lặp 5 lần pass), đánh dấu TASK-06..11 `done`. Plan giữ `status: in_progress` (không đặt `completed`) vì còn 2 phép kiểm DB thật `not_run` theo validator và chưa được duyệt apply migration; bổ sung ghi chú sửa harness `RunSta` cho BUG-2; các mục DB thật/ApiLive/kiểm tra trực quan app giữ `not_run`.
