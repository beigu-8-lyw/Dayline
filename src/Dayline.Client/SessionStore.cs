using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Dayline.Client;

// Bind remembered sessions to this Windows account and API origin. Never store a password.
internal sealed class SessionStore(Uri server)
{
    private readonly byte[] entropy = Encoding.UTF8.GetBytes(server.GetLeftPart(UriPartial.Authority));
    private readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Dayline", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(server.GetLeftPart(UriPartial.Authority)))) + ".session");

    public LoginSession? Read()
    {
        try
        {
            if (!File.Exists(file)) return null;
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(file), entropy, DataProtectionScope.CurrentUser);
            var session = JsonSerializer.Deserialize<LoginSession>(bytes);
            if (session != null && DateTime.SpecifyKind(session.ExpiresAt, DateTimeKind.Utc) > DateTime.UtcNow) return session;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException or JsonException) { }
        return null;
    }

    public bool Write(LoginSession? session)
    {
        try
        {
            if (session == null) File.Delete(file);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllBytes(file, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(session),
                    entropy, DataProtectionScope.CurrentUser));
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException) { return false; }
    }
}

internal sealed class SessionHandler(Action expired) : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var result = await base.SendAsync(request, ct).ConfigureAwait(false);
        if (result.StatusCode == HttpStatusCode.Unauthorized) expired();
        return result;
    }
}
