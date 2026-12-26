using System.Text;
using CreatorFlow.Api.Repositories.Demo;
using CreatorFlow.Api.Services.Auth;
using CreatorFlow.Data;
using CreatorFlow.Demo;
using Npgsql;

namespace CreatorFlow.Api.Services.Demo;

internal static class DevSeedCommand
{
    internal const string DatabaseName = "creatorflow_dev";

    internal static bool IsLocalTarget(string environment, NpgsqlConnectionStringBuilder target) =>
        string.Equals(environment, Environments.Development, StringComparison.OrdinalIgnoreCase)
        && (target.Host?.ToLowerInvariant() is "localhost" or "127.0.0.1" or "::1")
        && target.Database == DatabaseName;

    public static async Task<int> RunAsync(IHostEnvironment environment, IConfiguration configuration)
    {
        try
        {
            var target = new NpgsqlConnectionStringBuilder(DatabaseConfiguration.GetConnectionString(configuration));
            if (!IsLocalTarget(environment.EnvironmentName, target))
            {
                Console.Error.WriteLine("Chỉ seed creatorflow_dev trên PostgreSQL loopback trong Development.");
                return 1;
            }

            target.SearchPath = "public";
            Console.WriteLine($"Đích local: {target.Host}:{target.Port}/{DatabaseName}");
            var factory = new NpgsqlConnectionFactory(target.ConnectionString);
            var service = new DevSeedService(new DevSeedRepository(factory));
            bool created = await service.SeedAsync(ReadPassword, DateTime.UtcNow.Date);
            Console.WriteLine(created
                ? "Đã tạo Project demo, 3 tài khoản, 35 nội dung và 25 ý tưởng."
                : "Project demo đã được khởi tạo. Giữ nguyên dữ liệu và mật khẩu hiện có.");
            return 0;
        }
        catch (DevSeedException error)
        {
            Console.Error.WriteLine(error.Message);
        }
        catch (PostgresException error)
        {
            Console.Error.WriteLine($"PostgreSQL từ chối thao tác ({error.SqlState}). Kiểm tra schema 01, 04–10 và quyền truy cập.");
        }
        catch (Exception)
        {
            // Không in exception có thể chứa cấu hình hoặc giá trị tham số.
            Console.Error.WriteLine("Không thể hoàn tất seed. Kiểm tra cấu hình, kết nối PostgreSQL và terminal tương tác.");
        }
        return 1;
    }

    private static string ReadPassword()
    {
        if (Console.IsInputRedirected)
            throw new DevSeedException("Hãy chạy lệnh seed trong terminal tương tác.");
        Console.WriteLine(PasswordPolicy.Description);
        string password = ReadHidden("Mật khẩu local dùng cho ba tài khoản mẫu: ");
        if (password != ReadHidden("Nhập lại mật khẩu: "))
            throw new DevSeedException("Mật khẩu xác nhận không khớp.");
        return password;
    }

    private static string ReadHidden(string prompt)
    {
        Console.Write(prompt);
        var input = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return input.ToString(); }
            if (key.Key == ConsoleKey.Escape) throw new DevSeedException("Đã hủy seed.");
            if (key.Key == ConsoleKey.Backspace && input.Length > 0) input.Length--;
            else if (!char.IsControl(key.KeyChar)) input.Append(key.KeyChar);
        }
    }
}

internal sealed class DevSeedException(string message) : Exception(message) { }

internal sealed class DevSeedService(IDevSeedRepository repository)
{
    internal async Task<bool> SeedAsync(Func<string> readPassword, DateTime today)
    {
        if (await repository.AlreadySeededAsync()) return false;
        string password = readPassword();
        if (PasswordPolicy.Validate(password) is string error) throw new DevSeedException(error);
        var hashes = DemoProject.Members.ToDictionary(m => m.Key, _ => BCrypt.Net.BCrypt.HashPassword(password));
        return await repository.InsertAsync(hashes, today);
    }
}
