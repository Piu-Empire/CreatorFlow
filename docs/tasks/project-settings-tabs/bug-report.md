# Bug report — Project Settings tabs (sau lần build + test non-DB đầu tiên của TASK-06..11)

- Ngày: 2026-12-26
- Phạm vi: TASK-06..11 (chưa sửa code trong lúc điều tra/chạy test)
- Trạng thái: đã sửa và xác minh (BUG-1, BUG-2)

## Kết quả đo được trước khi sửa

1. `dotnet build CreatorFlow.slnx --configuration Release`:
   - Lần 1 fail 3 lỗi cú pháp/phạm vi biến của code mới (`UiTheme` thiếu `using CreatorFlow.Helpers;` tại `ProjectInvitationsPanel.cs`; `loadProjectId` khai trong `try` nhưng dùng ở `catch` tại `ProjectSettingsTabContent.cs` dòng 434 và 607). Đã sửa đúng 3 dòng lỗi cú pháp đó để hoàn tất bước build đã được duyệt.
   - Lần 2: **Build succeeded, 0 error** (13 warning, trong đó warning NU1903 `Microsoft.Bcl.Cryptography` đã tồn tại từ trước và vài warning nullable/event chưa dùng).
2. `dotnet test tests/CreatorFlow.Api.Tests/CreatorFlow.Api.Tests.csproj` (filter CI non-DB): **530 passed, 0 failed, 0 skipped** (bao gồm `ProjectMembersServiceTests` và `ProjectRoutingTests` đã cập nhật).
3. `dotnet test tests/CreatorFlow.IntegrationTests/CreatorFlow.IntegrationTests.csproj` (filter CI non-DB/ApiLive): **559 passed, 8 failed, 0 skipped** trên tổng 567 test. Các test mới về 6 tab non-owner, `ChangeRole`/`ViewMembers` + cache hit, race chuyển dự án, chuyển tab nhanh, 4 loại lỗi classifier và `LocalizedScreenTests` đều pass.

## BUG-1: `Management_DangerZoneOnlyCurrentOwner_ArchivedRowsCannotSwitch` fail 6/6 DataRow

- Bằng chứng: fail tại `ProjectShellTests.cs:224` — `Assert.IsFalse(Descendants(settings).OfType<TextBox>().Any())` nhận `actual: true` cho cả OWNER, MANAGER, CREATOR (VI/EN).
- Root cause: `ProjectInvitationsPanel` gọi `BuildOwnerForm()` ngay trong constructor (để phục vụ wrapper `InviteMemberDialog` và `LocalizedScreenTests` không gọi `LoadAsync`). Nhờ đó `txtEmail` (`TextBox`) tồn tại trong cây control của `ProjectSettingsControl` kể cả khi panel đang `Visible = false` ở tab Manage. `Descendants(...)` duyệt mọi control kể cả invisible nên điều kiện không có TextBox ở màn Manage bị vi phạm.
- Cách sửa đề xuất (tối thiểu, đúng thiết kế inline):
  - Bỏ lời gọi `BuildOwnerForm()` trong constructor `ProjectInvitationsPanel`; panel khởi tạo `Rows` rỗng và chỉ dựng form ở `LoadAsync` cho Owner (hoặc hiện text lý do cho non-owner/service null tùy nhánh).
  - Thêm method nội bộ `EnsureOwnerFormForStandalone()` (dựng form nếu `lvInvitations is null` và `isOwner`) và gọi nó từ 2 constructor của wrapper `InviteMemberDialog` sau khi tạo panel, để `LocalizedScreenTests` vẫn thấy đúng 1 `ComboBox` và 1 `ListView` mà không cần `LoadAsync`.
  - Ở nhánh Owner `service is null`: vẫn hiện text `SettingsInvitationsUnavailable` và form bị khóa như hiện tại (test mới cho Owner null backend đang assert button Gửi disabled và 4 cột ListView).
- Phạm vi file: `src/CreatorFlow/Controls/ProjectInvitationsPanel.cs`, `src/CreatorFlow/Forms/ProjectSettings/InviteMemberDialog.cs`.
- Rủi ro: thấp; không đổi business rule hay DTO.

## BUG-2: `SettingsTabs_Invitations_HandleOwnerBackendAndUnavailableStates_AndBlockDoubleSubmit` fail cả vi-VN lẫn en-US

- Bằng chứng:
  - vi-VN: mọi assertion trong test đã pass, crash ở bước dispose `settings` cuối `using` (dòng 388) với `InvalidOperationException: Value Dispose() cannot be called while doing CreateHandle()` tại `ProjectInvitationsPanel.Dispose` (`base.Dispose(disposing)`).
  - en-US: thread STA không kết thúc trong 15s (`UX fixture did not finish` tại `RunSta`).
  - Panel Thành viên cũng dùng `RoundedSurfacePanel`/`ComboBox` nhưng dispose bình thường trong các test khác -> loại trừ `RoundedSurfacePanel` là nguyên nhân chính.
- Root cause: `ProjectInvitationsPanel` override `OnLayout` và ghi `lv.Columns[0..3].Width = ...` mỗi lần layout (dòng 402–405). Mỗi lần `Rows`/`TableLayoutPanel` thêm/xóa/dispose control hoặc `ListView` thay đổi kích thước, `OnLayout` lại bắn lệnh chỉnh độ rộng cột native của `ListView` (`LVM_SETCOLUMNWIDTH`/`WM_NOTIFY`). Việc thay đổi thuộc tính native của ListView trong `OnLayout` gây re-entrancy layout/native message ngay cả trong lúc dispose; một `ListView` (hoặc control con) rơi vào trạng thái cờ `CreatingHandle` còn kẹt khi `Dispose` chạy tiếp (hoặc `SendMessage` chờ native message loop trong lúc pump `DoEvents` ở en-US). Ngoài ra `Dispose` của panel không chặn re-entrancy.
- Cách sửa đề xuất:
  - Xóa ghi đè `OnLayout` chỉnh độ rộng cột ListView. Thay vào đó đặt độ rộng cột ban đầu hợp lý ngay khi tạo `ListView` và chỉ cập nhật lại trong hàm `AdjustListColumns()` riêng có guard (`lv is { IsDisposed: false, Disposing: false, IsHandleCreated: true }` và cờ `adjustingColumns` chống re-entrancy), gọi từ `LoadAsync` sau khi populate — tuyệt đối không gọi từ `OnLayout` hay đường dispose.
  - Thêm cờ `disposedState` trong `ProjectInvitationsPanel.Dispose`: chỉ thực hiện cancel/dispose CTS một lần (`ObjectDisposedException` an toàn), không thao tác `Rows`/`ListView` trong `Dispose`, gọi `base.Dispose(disposing)` ở cuối.
  - Sửa nốt warning nullable nhỏ tại `ProjectInvitationsPanel.cs:308` (`formMessage` đã kiểm null thông qua biến cục bộ `var msg = formMessage` trước khi invoke) cho sạch build.
- Phạm vi file: chỉ `src/CreatorFlow/Controls/ProjectInvitationsPanel.cs` (kèm 2 dòng gọi standalone ở `InviteMemberDialog.cs` cho BUG-1).
- Rủi ro: thấp. Không đổi API/backend/DB, không sửa assertion của các test nghiệp vụ khác (`LocalizedScreenTests` và `Management_DangerZone...` được giữ nguyên ý nghĩa gốc).
- Sau khi sửa: chạy lại `dotnet build CreatorFlow.slnx --configuration Release` và đúng 2 lệnh `dotnet test` non-DB theo filter CI đã duyệt để xác nhận 0 failed.

## Cập nhật sau lần sửa BUG-1/BUG-2 (đã được duyệt) và chạy lại lần 2

- Build: **Build succeeded, 0 error** (12 warning, toàn bộ là warning có sẵn từ trước hoặc NU1903; không có warning mới trong code vừa sửa).
- API non-DB: **530 passed, 0 failed, 0 skipped**.
- Integration non-DB: **565 passed, 2 failed, 0 skipped** trên tổng 567.
  - BUG-1: **đã hết** — cả 6 ca `Management_DangerZoneOnlyCurrentOwner_ArchivedRowsCannotSwitch` đều pass.
  - BUG-2: **vẫn còn đúng 2 ca** `SettingsTabs_Invitations_HandleOwnerBackendAndUnavailableStates_AndBlockDoubleSubmit` (vi-VN và en-US). Cả 2 ca đều fail nhanh (~450ms) tại `settings.Dispose()` cuối block 2 (dòng 388) với cùng lỗi `InvalidOperationException: Value Dispose() cannot be called while doing CreateHandle()` tại `ProjectInvitationsPanel.Dispose` dòng 408 (`base.Dispose(disposing)`). Toàn bộ assertion nghiệp vụ trong block 1 và block 2 đều pass trước khi dispose. Việc bỏ `OnLayout` và thêm cờ chống re-entrancy trong `Dispose` **không giải quyết được BUG-2** → giả thuyết cũ (re-entrancy do chỉnh cột ListView trong `OnLayout`) bị bác bỏ.

### Điều tra lại BUG-2 (chỉ đọc code/nguồn WinForms, không sửa code)

- Stack trace đầy đủ (không bị cắt) chỉ gồm đúng 4 frame `System.Windows.Forms.Control.Dispose(Boolean)` lồng nhau phía trên `ProjectInvitationsPanel.Dispose` (dòng 408), phía dưới là `Control.Dispose`/`ContainerControl.Dispose`/`ProjectSettingsControl.Dispose` rồi trực tiếp tới `ProjectShellTests` dòng 388. Không hề có frame `CreateHandle`, `DestroyHandle`, `WndProc`, `OnHandleDestroyed`, `OnLayout` hay message pump nào trên stack của thread STA.
- Kiểm tra IL của đúng runtime đang chạy (`Microsoft.WindowsDesktop.App 10.0.12`, `System.Windows.Forms.dll`):
  - `Control.CreateHandle()` đặt cờ `CreatingHandle` (0x40000) trong `try` và **luôn xóa trong `finally`** (`SetExtendedState(262144, false); endfinally`).
  - `Control.Dispose(bool)` chỉ ném `InvalidOperationException` với thông điệp `Dispose() cannot be called while doing CreateHandle()` khi `GetExtendedState(262144)` đang bật, tức **chỉ có thể đúng khi một thread khác đang thực sự chạy `CreateHandle()` của control đó** (hoặc cờ bị ghi đè do thread khác gọi `SetState` không đồng bộ — `_state`/`_extendedState` là bitfield không lock).
  - Vì `CreateHandle` không nằm trên stack thread STA, kết luận: **control con bên trong `ProjectInvitationsPanel` đang được tạo handle từ một thread khác (ThreadPool) đúng lúc thread STA gọi `settings.Dispose()`**.
- Nguồn gốc thread khác — nằm ở test harness `ProjectShellTests.RunSta`, không phải ở code sản phẩm:
  - `RunSta` tạo thread STA trần, không có message loop thường trực. `Control` constructor cài `WindowsFormsSynchronizationContext` một lần.
  - `Complete(...)` và `PumpUntil(...)` gọi `Application.DoEvents()`. Trong WinForms 10, `Application.DoEvents()` → `ThreadContext.RunMessageLoop(msoloop.DoEvents, null)` → `RunMessageLoopInner` tăng `_messageLoopCount` lên 1 rồi giảm về 0 trong `finally`, khiến `WindowsFormsSynchronizationContext.Uninstall(turnOffAutoInstall: false)` chạy và **thay `SynchronizationContext.Current` bằng một `new SynchronizationContext()` trần** (`WindowsFormsSynchronizationContext.cs` dòng 156–178; `Application.ThreadContext.cs` dòng 783–818).
  - Sau lần `Application.DoEvents()` đầu tiên, mọi `await` trong UI (`ProjectInvitationsPanel.LoadAsync`, `SendInvitationAsync`, `ProjectMembersPanel`, `ProjectSettingsControl.LoadProjectAsync`...) đều capture context trần này; `SynchronizationContext.Post` mặc định của nó đẩy continuation lên **ThreadPool**, nên continuation chạm trực tiếp vào control WinForms từ thread nền.
  - Block 1 (Owner + `service == null`) không có `await Task.Run` → chạy đồng bộ hoàn toàn → dispose bình thường.
  - Block 2: `SendInvitationAsync` continuation (chạy trên ThreadPool sau khi `gate.Set()`) làm `lvInvitations.Items.Insert(0, ...)` trước rồi mới `UpdateListTitle`, `txtEmail.Clear()`, `ShowMessage`, `MessageRequested` → `RequestLayout()`/`ArrangePage()`, `SetFormEnabled(true)`... Trong khi đó `PumpUntil(() => lv.Items.Count == 2)` thấy điều kiện đúng ngay sau `Items.Insert` và thoát, test chạy tiếp `settings.Dispose()` trên STA **song song** với phần còn lại của continuation trên ThreadPool (đang đổi `Enabled`/`Text`/layout và có thể tạo handle control con) → va chạm `CreateHandle`/`Dispose`, ném đúng lỗi trên (và ở lần chạy 1 là treo 15s do marshaling chéo thread).
  - Trong ứng dụng thật, `Application.Run` giữ `_messageLoopCount >= 1` nên `WindowsFormsSynchronizationContext` không bị gỡ và continuation luôn quay về UI thread; các panel khác dùng cùng pattern `await Task.Run(...)` của app. Vì vậy sửa ở harness là đúng chỗ và giữ test phản ánh đúng mô hình threading của production.

### Cách sửa BUG-2 đề xuất (harness test, tối thiểu)

- Chỉ sửa `ProjectShellTests.RunSta`: trên thread STA của test, tắt auto-install cục bộ (`WindowsFormsSynchronizationContext.AutoInstall = false`, thuộc tính `[ThreadStatic]`) và cài thủ công một `WindowsFormsSynchronizationContext` (`SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext())`) trước khi chạy `action()`.
  - Khi đó `DoEvents()` vẫn gọi `Uninstall(turnOffAutoInstall: false)` nhưng điều kiện `AutoInstall` đã false nên **không** thay context; mọi continuation `await` được post về đúng thread STA qua `MarshallingControl.BeginInvoke` và được `Application.DoEvents()` bơm lên, giống hệt `Application.Run`.
  - Không cần sửa code sản phẩm cho BUG-2; không nới lỏng assertion nào.
- Phạm vi file: `tests/CreatorFlow.IntegrationTests/ApiClients/ProjectShellTests.cs` (chỉ hàm `RunSta`).
- Rủi ro: thấp. Các test hiện có đều giả định continuation chạy trên STA; giữ context WinForms giúp loại bỏ race chéo thread ngẫu nhiên (kể cả lần treo 15s cũ). Cần chạy lại toàn bộ 2 suite non-DB để xác nhận không có test nào phụ thuộc hành vi context trần trước đây.
- Sau khi sửa: chạy lại `dotnet build CreatorFlow.slnx --configuration Release` và đúng 2 lệnh `dotnet test` non-DB theo filter CI đã duyệt để xác nhận 0 failed.

## Kết quả sau khi sửa (đã chạy thật, được duyệt)

- Đã áp dụng đúng phạm vi được duyệt:
  - BUG-1: `src/CreatorFlow/Controls/ProjectInvitationsPanel.cs` (bỏ dựng form trong constructor, thêm `EnsureOwnerFormForStandalone`) và `src/CreatorFlow/Forms/ProjectSettings/InviteMemberDialog.cs` (gọi standalone cho wrapper).
  - BUG-2: chỉ `tests/CreatorFlow.IntegrationTests/ApiClients/ProjectShellTests.cs` hàm `RunSta` — tắt `WindowsFormsSynchronizationContext.AutoInstall` cục bộ trên thread STA, cài `new WindowsFormsSynchronizationContext()` thủ công, khôi phục `SynchronizationContext` và `AutoInstall` trong `finally`, thêm `VerifyAwaitContinuationRunsOnSta` dùng `await Task.Run(() => 0)` + `Complete` để assert continuation quay lại đúng thread STA ban đầu. Không sửa code sản phẩm cho BUG-2, không tắt kiểm tra cross-thread, không bỏ assertion, không skip test, không dùng delay che lỗi.
- Kết quả chạy thật sau sửa:
  - `dotnet build CreatorFlow.slnx --configuration Release`: **Build succeeded, 0 error, 13 warning** (6× NU1903 `Microsoft.Bcl.Cryptography` có sẵn; 3× CS8602 `ContentDetailPanel.cs`; 3× CS0067 `IdeaBankControl`/`NotificationPanelControl`/`SidebarControl`; 1× CS8524 `FakeNotificationRepository` — toàn bộ là warning có sẵn, không phát sinh warning mới).
  - `dotnet test tests/CreatorFlow.Api.Tests/CreatorFlow.Api.Tests.csproj --configuration Release --no-build --no-restore --filter "FullyQualifiedName!~CreatorFlow.Api.Tests.Database"`: **Failed: 0, Passed: 530, Skipped: 0, Total: 530**.
  - `dotnet test tests/CreatorFlow.IntegrationTests/CreatorFlow.IntegrationTests.csproj --configuration Release --no-build --no-restore --filter "FullyQualifiedName!~CreatorFlow.IntegrationTests.Database&TestCategory!=ApiLive"`: **Failed: 0, Passed: 567, Skipped: 0, Total: 567** (bao gồm 6 ca `Management_DangerZone...`, toàn bộ test `SettingsTabs_*`, `LocalizedScreenTests`; probe `VerifyAwaitContinuationRunsOnSta` pass ở mọi lần gọi `RunSta`).
  - Chạy lặp 5 lần filter `FullyQualifiedName~SettingsTabs_Invitations_HandleOwnerBackendAndUnavailableStates_AndBlockDoubleSubmit`: cả 5 lần đều **Passed: 2, Failed: 0** (vi-VN + en-US), không tái hiện race/dispose/hang.
- Phần chưa kiểm chứng (giữ trung thực): chưa apply migration `database/11_project_platforms.sql` lên DB thật, chưa chạy test filter `Database` hoặc `ApiLive`, chưa mở app kiểm tra trực quan, chưa commit/branch/push/deploy — đều cần phê duyệt riêng.
