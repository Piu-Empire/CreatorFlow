using System.Globalization;
using System.Resources;

namespace CreatorFlow;

internal static class Ui
{
    private static readonly ResourceManager Strings = new("CreatorFlow.Resources.Strings", typeof(Ui).Assembly);
    private static readonly string SettingsFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CreatorFlow", "language.txt");
    private static event Action? Changed;
    public static bool English => CultureInfo.CurrentUICulture.Name == "en-US";

    public static void Initialize()
    {
        string? language = null;
        try { language = File.ReadAllText(SettingsFile).Trim(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Apply(language == "en-US");
    }

    private static void Apply(bool english)
    {
        var culture = CultureInfo.GetCultureInfo(english ? "en-US" : "vi-VN");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = culture;
    }

    public static string T(string key)
    {
        if (English && Strings.GetResourceSet(CultureInfo.CurrentUICulture, true, false)?.GetString(key) == null)
            System.Diagnostics.Trace.TraceWarning("Missing en-US resource: {0}", key);
        return Strings.GetString(key) ?? Strings.GetString("GenericError")!;
    }

    public static void Observe(Control owner, Action update)
    {
        Changed += update;
        owner.Disposed += (_, _) => Changed -= update;
        update();
    }

    // Chỉ đăng ký các nhãn tĩnh trước khi nạp dữ liệu người dùng.
    public static void BindCaptions(Control parent)
    {
        if (parent is not TextBoxBase && parent is not ComboBox && Key(parent.Text) is string key)
            Observe(parent, () => parent.Text = T(key));
        if (parent is TextBox box && Key(box.PlaceholderText) is string hint)
            Observe(box, () => box.PlaceholderText = T(hint));
        foreach (Control child in parent.Controls) BindCaptions(child);
    }

    public static FlowLayoutPanel LanguagePicker()
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.White };
        var caption = new Label { AutoSize = true, Margin = new Padding(4, 7, 6, 0) };
        var choices = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        choices.Items.AddRange(["Tiếng Việt", "English"]);
        row.Controls.AddRange([caption, choices]);
        Observe(row, () =>
        {
            choices.SelectedIndex = English ? 1 : 0;
            choices.AccessibleName = caption.Text = T("Language");
        });
        choices.SelectionChangeCommitted += (_, _) =>
        {
            if ((choices.SelectedIndex == 1) == English) return;
            Apply(choices.SelectedIndex == 1);
            Changed?.Invoke();
            foreach (Form form in Application.OpenForms)
            {
                form.PerformLayout();
                form.Invalidate(true);
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
                File.WriteAllText(SettingsFile, CultureInfo.CurrentUICulture.Name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(row, T("SessionOnly"), T("Language"));
            }
        };
        return row;
    }

    public static string Error(Exception error) => error switch
    {
        ApiClients.ApiBusinessException business => business.Code switch
        {
            "invalid_credentials" => T("InvalidCredentials"),
            "email_in_use" => T("EmailInUse"),
            "email_unavailable" => T("NewEmail"),
            "invalid_code" or "invalid_otp" or "expired_code" => T("InvalidCode"),
            "forbidden" or "not_member" => T("NoAccess"),
            "unauthorized" or "session_expired" => T("ExpiredSession"),
            "not_found" => T("MissingItem"),
            "rate_limited" or "quota_exceeded" => T("Limit"),
            "validation_error" or "validation_failed" => T("InvalidInput"),
            _ => T("GenericError")
        },
        ApiClients.ApiException { Kind: ApiClients.ApiErrorKind.Timeout } or TimeoutException => T("Timeout"),
        ApiClients.ApiException { Kind: ApiClients.ApiErrorKind.Network } => T("Offline"),
        Services.Exceptions.UnauthorizedWorkflowActionException => T("NoAccess"),
        Services.Exceptions.ContentValidationException { Code: "published_schedule_locked" } => T("PublishedScheduleLocked"),
        Services.Exceptions.ContentValidationException { Code: "publish_conflict" } => T("PublishConflict"),
        Services.Exceptions.ContentValidationException => T("InvalidInput"),
        _ => T("GenericError")
    };

    public static string IdeaStatusLabel(Models.Enums.IdeaStatus status) => status switch
    {
        Models.Enums.IdeaStatus.Draft => T("IdeaDraftLabel"),
        Models.Enums.IdeaStatus.Backlog => T("IdeaBacklogLabel"),
        Models.Enums.IdeaStatus.Converted => T("IdeaConvertedLabel"),
        Models.Enums.IdeaStatus.Archived => T("Archived"),
        _ => status.ToString()
    };

    internal sealed record Choice(string Code, string Label)
    {
        public override string ToString() => Label;
    }

    public static string AdminStatus(string code) => code switch
    {
        "ACTIVE" => T("Active"),
        "LOCKED" => T("Locked2"),
        "DISABLED" => T("Disabled3"),
        "EXPIRED" => T("Expired"),
        "CANCELLED" => T("Cancelled"),
        "OPEN" => T("AdminReportOpen"),
        "IN_REVIEW" => T("UnderReview"),
        "RESOLVED" => T("Resolved"),
        "REJECTED" => T("ReportRejectedLabel"),
        "IDEA" => T("Idea"),
        "SCRIPT" => T("Script"),
        "PRODUCTION" => T("Production"),
        "EDITING" => T("Editing"),
        "REVIEW" => T("Review"),
        "READY" => T("Ready"),
        "PUBLISHED" => T("Published"),
        "ARCHIVED" => T("Archived"),
        _ => code
    };

    public static string DatePattern => English ? "MM/dd/yyyy" : "dd/MM/yyyy";

    public static string Label(string source) => Key(source) is string key ? T(key) : source;

    private static string? Key(string source) => source switch
    {
        "Chào mừng trở lại" => "WelcomeBack",
        "Đăng nhập vào không gian làm việc của bạn" => "SignInToYourWorkspace",
        "Mật khẩu" => "Password",
        "Nhập mật khẩu" => "EnterYourPassword",
        "Quên mật khẩu?" => "ForgotYourPassword",
        "Đăng nhập" => "SignIn",
        "Chưa có tài khoản?" => "DonTHaveAnAccount",
        "Đăng ký" => "SignUp",
        "CreatorFlow — Đăng nhập" => "CreatorFlowSignIn",
        "ten@example.com" => "NameExampleCom",
        "Hồ sơ cá nhân" => "Profile",
        "Quản lý thông tin cá nhân, ảnh đại diện và bảo mật tài khoản." => "ManageYourPersonalDetailsPhotoAndAccount",
        "Chọn ảnh từ máy" => "ChoosePhoto",
        "Xóa ảnh" => "RemovePhoto",
        "Lưu thay đổi" => "SaveChanges",
        "Hủy thay đổi" => "DiscardChanges",
        "Đổi mật khẩu và đăng xuất" => "ChangePasswordAndSignOut",
        "Đăng xuất" => "SignOut",
        "Hiện mật khẩu" => "ShowPassword",
        "Ẩn mật khẩu" => "HidePassword",
        "Hoặc dùng URL ảnh (tùy chọn)" => "OrUseAnImageURLOptional",
        "Tên hiển thị" => "DisplayName",
        "Email (chỉ đọc)" => "EmailReadOnly",
        "Mật khẩu hiện tại" => "CurrentPassword",
        "Mật khẩu mới" => "NewPassword",
        "Xác nhận mật khẩu mới" => "ConfirmNewPassword",
        "Thông tin cá nhân" => "PersonalInformation",
        "Bảo mật" => "Security",
        "Cập nhật ảnh đại diện và tên hiển thị của bạn." => "UpdateYourPhotoAndDisplayName",
        "JPEG hoặc PNG, tối đa 2 MiB. Ảnh chưa được lưu cho đến khi bạn bấm Lưu thay đổi." => "JPEGOrPNGUpTo2MiB",
        "Dùng URL HTTP/HTTPS. Nếu không có ảnh hoặc ảnh lỗi, hiển thị chữ viết tắt." => "UseAnHTTPOrHTTPSURLInitials",
        "Đổi mật khẩu thành công sẽ đăng xuất và yêu cầu bạn đăng nhập lại." => "AfterChangingYourPasswordSignInAgain",
        "Đổi mật khẩu" => "ChangePassword",
        "Phiên đăng nhập" => "Session",
        "Đăng xuất khỏi CreatorFlow trên thiết bị này." => "SignOutOfCreatorFlowOnThisDevice",
        "Tài khoản" => "Account",
        "Tài khoản cá nhân" => "PersonalAccount",
        "System Admin" => "SystemAdmin",
        "DỰ ÁN ĐANG MỞ" => "CurrentProjectHeading",
        "DỰ ÁN" => "ProjectHeading",
        "CÔNG VIỆC" => "WORK",
        "TRỢ LÝ AI" => "AIAssistantHeading",
        "QUẢN TRỊ" => "ADMIN",
        "Tổng quan" => "Overview",
        "Bảng sản xuất" => "ProductionBoard",
        "Kho nội dung" => "ContentLibrary",
        "Ngân hàng ý tưởng" => "IdeaBank",
        "Lịch xuất bản" => "PublishingCalendar",
        "Báo cáo" => "Reports",
        "Việc của tôi" => "MyTasks",
        "Hàng đợi duyệt" => "ReviewQueue",
        "Trợ lý AI" => "AIAssistant",
        "Cài đặt dự án" => "ProjectSettings",
        "Đang hoạt động" => "Active",
        "Tạo nội dung" => "CreateContent",
        "Tìm dự án, nội dung, ý tưởng, công việc..." => "SearchProjectsContentIdeasTasks",
        "Tìm kiếm toàn cục cần đăng nhập" => "SignInToSearch",
        "Chưa chọn dự án" => "NoProjectSelected",
        "Quản lý dự án" => "ManageProjects",
        "Thành viên" => "Members",
        "Lời mời" => "Invitations",
        "Vai trò & quyền" => "RolesAndPermissions",
        "Nền tảng" => "Platforms",
        "Tags" => "Tags",
        "Chưa khả dụng" => "Unavailable",
        "Quản trị người dùng" => "UserManagement",
        "Thống kê hệ thống" => "SystemStatistics",
        "Báo cáo vi phạm" => "AbuseReports",
        "Gói dịch vụ" => "Plans",
        "Đăng ký gói" => "Subscriptions",
        "Ngân hàng ý tưởng tập trung" => "AllIdeasInOnePlace",
        "Lưu trữ, phân loại và chuyển đổi ý tưởng thành kịch bản nhanh chóng." => "CollectIdeasOrganizeThemAndTurnThem",
        "Trợ lý AI gợi ý kịch bản" => "AIScriptAssistant",
        "Xây dựng dàn ý, mở đầu thu hút và tối ưu nội dung ngay trong trình soạn thảo." => "DraftAnOutlineCreateAHookAnd",
        "Liên kết nguồn & tài liệu" => "SourcesAndReferences",
        "Gắn tài liệu tham khảo và tái sử dụng nội dung gốc minh bạch." => "LinkReferencesAndTrackReusedMaterial",
        "Quy trình sản xuất trực quan" => "VisualProductionWorkflow",
        "Ý tưởng, kịch bản, sản xuất và xuất bản trên một bảng." => "FollowIdeasScriptsProductionAndPublishingOn",
        "Phân công & lịch sản xuất" => "AssignmentsAndSchedules",
        "Giao việc rõ ràng cho từng thành viên và theo dõi hạn chót sát sao." => "AssignTasksToTeamMembersAndTrack",
        "Phối hợp đa nền tảng" => "PlanAcrossPlatforms",
        "Chuẩn bị nội dung đồng bộ cho YouTube, TikTok, Facebook và Instagram." => "PrepareContentForYouTubeTikTokFacebookAnd",
        "Quản lý bản dựng & hậu kỳ" => "PostProduction",
        "Theo dõi tiến độ cắt dựng, chỉnh màu và hoàn thiện từng phiên bản." => "TrackCutsColorGradingAndFinalEdits",
        "Ghi chú chỉnh sửa chi tiết" => "RevisionNotes",
        "Lưu lại mọi yêu cầu sửa đổi rõ ràng, không thất lạc phản hồi." => "KeepFeedbackAndRequestedChangesTogether",
        "Tái sử dụng nội dung thông minh" => "ReuseContent",
        "Tạo clip ngắn phái sinh từ nội dung nguồn mà không thay đổi bản gốc." => "CreateShortClipsWithoutAlteringTheOriginal",
        "Kiểm duyệt & phân quyền rõ ràng" => "ReviewAndPermissions",
        "Phản hồi trực tiếp, theo dõi phiên bản và lịch sử minh bạch." => "FollowFeedbackVersionsAndHistory",
        "Vòng lặp phản hồi chuẩn xác" => "FeedbackAndRevisions",
        "Từ chối kèm góp ý bắt buộc và gửi duyệt lại không ghi đè lịch sử cũ." => "RequireFeedbackForRejectionAndKeepEvery",
        "Sẵn sàng xuất bản & đo lường" => "PublishAndMeasure",
        "Chốt nội dung đạt chuẩn và theo dõi hiệu suất trên từng nền tảng." => "ApproveContentAndTrackPerformanceOnEach",
        "Từ ý tưởng đến" => "FromIdeaTo",
        "nội dung hoàn chỉnh." => "FinishedContent",
        "Tất cả Sprint" => "AllSprints",
        "Đang mở" => "Open",
        "Đóng" => "Close",
        "Kiểm tra" => "Checklist",
        "Hoạt động" => "Activity",
        "Tham khảo" => "References",
        "Số liệu" => "Metrics",
        "OWNER" => "Owner",
        "MANAGER" => "Manager",
        "CREATOR" => "Creator",
        "ACTIVE" => "Active2",
        "LOCKED" => "Locked2",
        "DISABLED" => "Disabled3",
        "Kịch bản" => "Script",
        "Sản xuất" => "Production",
        "Hậu kỳ" => "Editing",
        "Kiểm duyệt" => "Review",
        "Short video" or "SHORT_VIDEO" => "ShortVideo",
        "Long video" => "LongVideo",
        "Livestream" => "LiveStream",
        "Reel" or "REEL" => "Reel",
        "Image post" or "IMAGE_POST" => "ImagePost",
        "Story" or "STORY" => "Story",
        "Article" or "ARTICLE" => "Article",
        "LONG_VIDEO" => "LongVideo",
        "IMAGE" => "Image",
        "POST" => "Post2",
        "LIVESTREAM" => "LiveStream",
        "PODCAST" => "Podcast",
        "PLANNED" => "Planned",
        "PUBLISHED" => "Published2",
        "Views" => "Views",
        "Likes" => "Likes",
        "Comments" => "Comments",
        "Shares" => "Shares",
        "Mọi trạng thái" => "AllStatuses",
        "Mọi nền tảng" => "AllPlatforms",
        "Tất cả trạng thái" => "AllStatuses2",
        "Tất cả tag" => "AllTags2",
        "Hồ sơ" => "Profile2",
        "Ít nhất 8 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt. Tối đa 72 byte UTF-8." => "UseAtLeast8CharactersWithUpper",
        _ => null
    };
}
