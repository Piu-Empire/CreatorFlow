#if DEBUG
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace CreatorFlow.ApiClients;

public sealed partial class ApiClient
{
    internal string? LocalDevPassword { get; private init; }

    internal static ApiClient StartLocalDev()
    {
        if (!Console.IsInputRedirected) throw new InvalidOperationException();
        using var input = new StreamReader(Console.OpenStandardInput(), Encoding.ASCII);
        return CreateLocalDev(input.ReadLine(), input.ReadLine());
    }

    public static ApiClient CreateLocalDev(string? thumbprint, string? encodedPassword)
    {
        if (thumbprint is not { Length: 64 } || !thumbprint.All(Uri.IsHexDigit) ||
            string.IsNullOrWhiteSpace(encodedPassword)) throw new InvalidOperationException();
        string password;
        try { password = Encoding.UTF8.GetString(Convert.FromBase64String(encodedPassword)); }
        catch (FormatException) { throw new InvalidOperationException(); }
        if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException();

        var origin = new Uri("https://127.0.0.1:5187/");
        var handler = new HttpClientHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            ServerCertificateCustomValidationCallback = (request, certificate, _, _) =>
                request.RequestUri is { } uri && uri.GetLeftPart(UriPartial.Authority) == origin.GetLeftPart(UriPartial.Authority)
                && certificate is not null && certificate.GetCertHashString(HashAlgorithmName.SHA256) == thumbprint
        };
        var client = new HttpClient(handler) { BaseAddress = origin, Timeout = TimeSpan.FromSeconds(30) };
        return new ApiClient(client, ownsHttpClient: true) { LocalDevPassword = password };
    }
}
#endif
