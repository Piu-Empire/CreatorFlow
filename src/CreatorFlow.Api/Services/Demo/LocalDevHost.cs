#if DEBUG
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CreatorFlow.Api.Repositories.Demo;
using CreatorFlow.Data;
using Npgsql;

namespace CreatorFlow.Api.Services.Demo;

internal static class LocalDevHost
{
    internal static bool Allowed(string environment, NpgsqlConnectionStringBuilder database) =>
        DevSeedCommand.IsLocalTarget(environment, database) && database.Host == "127.0.0.1"
        && database.Port == 5432 && database.SearchPath == "public";

    internal static async Task<X509Certificate2> ConfigureAsync(WebApplicationBuilder builder, string connection)
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected ||
            !Allowed(builder.Environment.EnvironmentName, new(connection)) ||
            builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
            throw new InvalidOperationException("Invalid local development target.");
        var seed = new DevSeedRepository(new NpgsqlConnectionFactory(connection));
        if (!await seed.AlreadySeededAsync()) throw new InvalidOperationException("Missing development seed.");

        builder.Logging.ClearProviders();
        builder.Configuration["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=CreatorFlow Local", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using var temporary = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
        // Schannel cần khóa gắn với chứng chỉ trong thời gian Kestrel chạy.
        var certificate = X509CertificateLoader.LoadPkcs12(temporary.Export(X509ContentType.Pfx), null,
            X509KeyStorageFlags.UserKeySet);
        builder.WebHost.ConfigureKestrel(server =>
            server.Listen(IPAddress.Loopback, 5187, endpoint => endpoint.UseHttps(certificate)));
        return certificate;
    }
}
#endif
