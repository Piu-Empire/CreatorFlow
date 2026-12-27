using System.Net;
using System.Net.Http;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Admin;
using CreatorFlow.Contracts.Auth;
using CreatorFlow.Contracts.Users;
using CreatorFlow.Contracts.Search;
using CreatorFlow.Models;

namespace CreatorFlow.Services;

// UI adapter only: backend owns validation, hashing, OTP and persistence.
public sealed class AuthApiFacade(ApiClient api, UserSession session)
{
    public UserSession Session => session;
#if DEBUG
    internal bool LocalDevEnabled => api.LocalDevPassword is not null;
    public Task<LoginResult> LoginLocalAsync(string role, CancellationToken token = default)
    {
        var member = Demo.DemoProject.Members.SingleOrDefault(m => m.Role == role);
        if (member is null || api.LocalDevPassword is not { } password)
            throw new InvalidOperationException("Local login unavailable.");
        return LoginAsync(member.Email, password, token);
    }
#endif

    public async Task<GlobalSearchResponse?> SearchGlobalAsync(string query, int limit = 30, CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return null;
        try
        {
            GlobalSearchResponse response = await api.SearchGlobalAsync(query, limit, credentials.Value.Token, token);
            token.ThrowIfCancellationRequested();
            return credentials.Value.Generation == session.Generation ? response : null;
        }
        catch (ApiBusinessException exception)
        {
            HandleUnauthorized(exception, credentials.Value.Generation);
            throw;
        }
    }

    public async Task<bool> IsEmailVerificationAvailableAsync(CancellationToken token = default) =>
        (await CapabilitiesAsync(token))?.EmailVerificationAvailable == true;
    public async Task<bool> IsPasswordResetAvailableAsync(CancellationToken token = default) =>
        (await CapabilitiesAsync(token))?.PasswordResetAvailable == true;
    private async Task<AuthCapabilitiesResponse?> CapabilitiesAsync(CancellationToken token)
    {
        try { return await api.SendJsonAsync<AuthCapabilitiesResponse>(HttpMethod.Get, "api/auth/capabilities", null, token: token); }
        catch (Exception exception) when (exception is ApiException or ApiBusinessException) { return null; }
    }

    public async Task<LoginResult> LoginAsync(string? email, string? password, CancellationToken token = default)
    {
        long generation = session.Generation;
        try
        {
            var response = await api.SendJsonAsync<LoginResponse>(HttpMethod.Post, "api/auth/login", new LoginRequest(email, password), token: token);
            token.ThrowIfCancellationRequested();
            return session.TrySetLogin(response, generation) ? LoginResult.Success() : LoginResult.Failure("Đăng nhập đã bị hủy.");
        }
        catch (ApiBusinessException exception)
        {
            if (exception.Code == "email_verification_required") return LoginResult.NeedsVerification(email?.Trim() ?? string.Empty);
            return LoginResult.Failure(Ui.Error(exception));
        }
        catch (ApiException exception) { return LoginResult.Failure(Ui.Error(exception)); }
    }

    public async Task<UserOperationResult> RegisterAsync(string? name, string? email, string? password, string? confirm, CancellationToken token = default)
    {
        try
        {
            await api.SendJsonAsync<RegisterResponse>(HttpMethod.Post, "api/auth/register", new RegisterRequest(name, email, password, confirm), token: token);
            return UserOperationResult.Success();
        }
        catch (ApiBusinessException exception) { return UserOperationResult.Failure(Ui.Error(exception), exception.ErrorField); }
        catch (ApiException exception) { return UserOperationResult.Failure(Ui.Error(exception)); }
    }

    public async Task<PasswordResetResult> RequestEmailVerificationAsync(string? email, CancellationToken token = default)
    {
        try
        {
            var response = await api.SendJsonAsync<VerificationRequestResponse>(HttpMethod.Post, "api/auth/email-verification/requests", new EmailCodeRequest(email), token: token);
            return new(true, Ui.T("CodeSent"), response.RequestId);
        }
        catch (ApiBusinessException exception) { return new(false, Ui.Error(exception), exception.RequestId, exception.ErrorField); }
        catch (ApiException exception) { return PasswordResetResult.Failure(Ui.Error(exception)); }
    }

    public async Task<PasswordResetResult> RequestPasswordResetAsync(string? email, CancellationToken token = default)
    {
        try
        {
            var response = await api.SendJsonAsync<ResetRequestResponse>(HttpMethod.Post, "api/auth/password-reset/requests", new EmailCodeRequest(email), token: token);
            return new(true, Ui.T("CodeSent"), response.RequestId);
        }
        catch (ApiBusinessException exception) { return PasswordResetResult.Failure(Ui.Error(exception), exception.ErrorField); }
        catch (ApiException exception) { return PasswordResetResult.Failure(Ui.Error(exception)); }
    }

    public Task<PasswordResetResult> ResendPasswordResetAsync(string? email, CancellationToken token = default) => RequestPasswordResetAsync(email, token);

    public Task<PasswordResetResult> VerifyEmailAsync(Guid id, string? code, CancellationToken token = default) =>
        ConfirmAsync("api/auth/email-verification/confirm", new VerifyEmailRequest(id, code), "Email đã xác minh. Vui lòng đăng nhập.", token);
    public Task<PasswordResetResult> ResetPasswordAsync(Guid id, string? code, string? password, string? confirm, CancellationToken token = default) =>
        ConfirmAsync("api/auth/password-reset/confirm", new ResetPasswordRequest(id, code, password, confirm), "Mật khẩu đã cập nhật. Vui lòng đăng nhập.", token);
    private async Task<PasswordResetResult> ConfirmAsync(string path, object request, string message, CancellationToken token)
    {
        try { await api.SendJsonAsync<ReloginResponse>(HttpMethod.Post, path, request, token: token); return new(true, message); }
        catch (ApiBusinessException exception) { return PasswordResetResult.Failure(Ui.Error(exception), exception.ErrorField); }
        catch (ApiException exception) { return PasswordResetResult.Failure(Ui.Error(exception)); }
    }

    private (string Token, long Generation)? Credentials()
    {
        if (session.IsAuthenticated) return (session.AccessToken!, session.Generation);
        session.Clear();
        return null;
    }
    private void HandleUnauthorized(ApiBusinessException exception, long generation)
    {
        if (exception.StatusCode == HttpStatusCode.Unauthorized && generation == session.Generation) session.Clear();
        if (exception.StatusCode == HttpStatusCode.Forbidden) session.NotifyAuthorizationRejected(generation);
    }

    public async Task<UserOperationResult> GetCurrentProfileAsync(CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return UserOperationResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var profile = await api.SendJsonAsync<ProfileResponse>(HttpMethod.Get, "api/users/me", null, credentials.Value.Token, token);
            return credentials.Value.Generation == session.Generation ? UserOperationResult.Success(ToProfile(profile)) : UserOperationResult.Failure("Phiên đã kết thúc.");
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return UserOperationResult.Failure(Ui.Error(exception), exception.ErrorField); }
        catch (ApiException exception) { return UserOperationResult.Failure(Ui.Error(exception)); }
    }

    public async Task<UserAvatar?> GetCurrentAvatarAsync(CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return null;
        try
        {
            byte[]? bytes = await api.GetAvatarAsync(credentials.Value.Token, token);
            if (bytes is null || credentials.Value.Generation != session.Generation) return null;
            using var image = CreatorFlow.Helpers.AvatarImageLoader.Decode(bytes);
            return image is null ? null : new(bytes, image.Width, image.Height);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return null; }
        catch (ApiException) { return null; }
    }

    public Task<AvatarPreviewResult> PreviewAvatarAsync(byte[] bytes, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using Image image = Image.FromStream(stream, false, true);
            // Local preview is rendering only. Original bytes are validated/normalized by the backend on Save.
            return Task.FromResult(new AvatarPreviewResult(new UserAvatar(bytes, image.Width, image.Height), null));
        }
        catch (Exception exception) when (exception is ArgumentException or System.Runtime.InteropServices.ExternalException or OutOfMemoryException)
        { return Task.FromResult(new AvatarPreviewResult(null, "Không thể xem trước ảnh này.")); }
    }

    public async Task<UserOperationResult> SaveCurrentProfileAvatarAsync(string? name, string? url, AvatarChange action, byte[]? bytes, CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return UserOperationResult.Failure("Vui lòng đăng nhập lại.");
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(name ?? string.Empty), "displayName");
        content.Add(new StringContent(url ?? string.Empty), "avatarUrl");
        content.Add(new StringContent(action.ToString()), "avatarAction");
        if (action == AvatarChange.Upload && bytes is not null) content.Add(new ByteArrayContent(bytes), "image", "avatar");
        try
        {
            var response = await api.SendMultipartAsync<ProfileResponse>("api/users/me/profile", content, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return UserOperationResult.Failure("Phiên đã kết thúc.");
            session.UpdateDisplayName(response.DisplayName, credentials.Value.Generation);
            return UserOperationResult.Success(ToProfile(response));
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return UserOperationResult.Failure(Ui.Error(exception), exception.ErrorField); }
        catch (ApiException exception) { return UserOperationResult.Failure(Ui.Error(exception)); }
    }

    public async Task<UserOperationResult> ChangePasswordAsync(string? current, string? password, string? confirm, CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return UserOperationResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            await api.SendJsonAsync<ReloginResponse>(HttpMethod.Post, "api/users/me/password", new ChangePasswordRequest(current, password, confirm), credentials.Value.Token, token);
            if (credentials.Value.Generation == session.Generation) session.Clear();
            return UserOperationResult.Success();
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return UserOperationResult.Failure(Ui.Error(exception), exception.ErrorField); }
        catch (ApiException exception) { return UserOperationResult.Failure(Ui.Error(exception)); }
    }
    public void Logout() => session.Clear();

    /// <summary>Tải danh sách người dùng cho System Admin (401 tự clear phiên, 403 giữ phiên).</summary>
    public async Task<AdminUsersResult> GetAdminUsersAsync(string? search, string? status, int limit, int offset,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminUsersResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.GetAdminUsersAsync(search, status, limit, offset, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminUsersResult.Failure("Phiên đã kết thúc.");
            return AdminUsersResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminUsersResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminUsersResult.Failure(Ui.Error(exception)); }
    }

    /// <summary>Khóa hoặc mở khóa một tài khoản (401 tự clear phiên, 403 giữ phiên).</summary>
    public async Task<AdminStatusResult> UpdateUserStatusAsync(long userId, string status,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminStatusResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.UpdateUserStatusAsync(userId, status, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminStatusResult.Failure("Phiên đã kết thúc.");
            return AdminStatusResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminStatusResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminStatusResult.Failure(Ui.Error(exception)); }
    }

    /// <summary>Tải danh sách báo cáo cho System Admin (401 tự clear phiên, 403 giữ phiên).</summary>
    public async Task<AdminReportsResult> GetAdminReportsAsync(string? search, string? status, int limit, int offset,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminReportsResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.GetAdminReportsAsync(search, status, limit, offset, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminReportsResult.Failure("Phiên đã kết thúc.");
            return AdminReportsResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminReportsResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminReportsResult.Failure(Ui.Error(exception)); }
    }

    /// <summary>Xử lý một báo cáo (401 tự clear phiên, 403 giữ phiên).</summary>
    public async Task<AdminReportHandleResult> HandleReportAsync(long reportId, string status, string? note,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminReportHandleResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.HandleReportAsync(reportId, status, note, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminReportHandleResult.Failure("Phiên đã kết thúc.");
            return AdminReportHandleResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminReportHandleResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminReportHandleResult.Failure(Ui.Error(exception)); }
    }
    // SCRUM-23: gói dịch vụ, đăng ký gói và thống kê hệ thống.

    public async Task<AdminPlansResult> GetAdminPlansAsync(CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminPlansResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.GetAdminPlansAsync(credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminPlansResult.Failure("Phiên đã kết thúc.");
            return AdminPlansResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminPlansResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminPlansResult.Failure(Ui.Error(exception)); }
    }

    public async Task<AdminPlanSaveResult> CreateAdminPlanAsync(CreatePlanRequest request,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminPlanSaveResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.CreateAdminPlanAsync(request, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminPlanSaveResult.Failure("Phiên đã kết thúc.");
            return AdminPlanSaveResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminPlanSaveResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminPlanSaveResult.Failure(Ui.Error(exception)); }
    }

    public async Task<AdminPlanSaveResult> UpdateAdminPlanAsync(long planId, UpdatePlanRequest request,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminPlanSaveResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.UpdateAdminPlanAsync(planId, request, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminPlanSaveResult.Failure("Phiên đã kết thúc.");
            return AdminPlanSaveResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminPlanSaveResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminPlanSaveResult.Failure(Ui.Error(exception)); }
    }

    public async Task<AdminSubscriptionsResult> GetAdminSubscriptionsAsync(string? status, long? planId,
        string? search, int limit, int offset, CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminSubscriptionsResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.GetAdminSubscriptionsAsync(status, planId, search, limit, offset,
                credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminSubscriptionsResult.Failure("Phiên đã kết thúc.");
            return AdminSubscriptionsResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminSubscriptionsResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminSubscriptionsResult.Failure(Ui.Error(exception)); }
    }

    public async Task<AdminSubscriptionSaveResult> CreateAdminSubscriptionAsync(CreateSubscriptionRequest request,
        CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminSubscriptionSaveResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.CreateAdminSubscriptionAsync(request, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminSubscriptionSaveResult.Failure("Phiên đã kết thúc.");
            return AdminSubscriptionSaveResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminSubscriptionSaveResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminSubscriptionSaveResult.Failure(Ui.Error(exception)); }
    }

    public async Task<AdminSubscriptionSaveResult> UpdateAdminSubscriptionAsync(long subscriptionId,
        UpdateSubscriptionRequest request, CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminSubscriptionSaveResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.UpdateAdminSubscriptionAsync(subscriptionId, request, credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminSubscriptionSaveResult.Failure("Phiên đã kết thúc.");
            return AdminSubscriptionSaveResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminSubscriptionSaveResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminSubscriptionSaveResult.Failure(Ui.Error(exception)); }
    }

    public async Task<AdminStatisticsResult> GetAdminStatisticsAsync(CancellationToken token = default)
    {
        var credentials = Credentials();
        if (credentials is null) return AdminStatisticsResult.Failure("Vui lòng đăng nhập lại.");
        try
        {
            var response = await api.GetAdminStatisticsAsync(credentials.Value.Token, token);
            if (credentials.Value.Generation != session.Generation) return AdminStatisticsResult.Failure("Phiên đã kết thúc.");
            return AdminStatisticsResult.Success(response);
        }
        catch (ApiBusinessException exception) { HandleUnauthorized(exception, credentials.Value.Generation); return AdminStatisticsResult.Failure(Ui.Error(exception)); }
        catch (ApiException exception) { return AdminStatisticsResult.Failure(Ui.Error(exception)); }
    }

    private static UserProfile ToProfile(ProfileResponse profile)
    {
        if (!Enum.TryParse(profile.AccountStatus, true, out CreatorFlow.Models.Enums.AccountStatus status) || !Enum.IsDefined(status))
            throw new ApiException(ApiErrorKind.InvalidResponse, "API trả trạng thái hồ sơ không hợp lệ.");
        return new() { UserId = profile.UserId, Email = profile.Email, DisplayName = profile.DisplayName, AvatarUrl = profile.AvatarUrl,
            IsSystemAdmin = profile.IsSystemAdmin, AccountStatus = status };
    }
}
