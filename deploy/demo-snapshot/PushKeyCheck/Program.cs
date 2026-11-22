using Microsoft.AspNetCore.DataProtection;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

try
{
    if (args is ["transport", ..])
    {
        using var http = new HttpClient();
        foreach (var url in args.Skip(1))
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url)
            {
                Version = url.Contains("ai-demo-tls", StringComparison.Ordinal) ? HttpVersion.Version11 : HttpVersion.Version20,
                VersionPolicy = HttpVersionPolicy.RequestVersionExact
            };
            using var response = await http.SendAsync(request);
            if (!response.IsSuccessStatusCode || response.Version != request.Version) throw new HttpRequestException();
        }
        Console.WriteLine($"Linux default TLS trust: {args.Length - 1} service endpoints verified (HTTP/2 for .NET)");
        return 0;
    }
    if (args.Length != 2) return 2;
    var provider = DataProtectionProvider.Create(new DirectoryInfo(args[0]),
        options => options.SetApplicationName("BizConnect.Notification.Push"));
    var protector = provider.CreateProtector("BizConnect.Notification.AndroidFcmToken.v1");
    var tokens = JsonSerializer.Deserialize<Token[]>(File.ReadAllText(args[1]))!;
    foreach (var token in tokens)
    {
        var plain = protector.Unprotect(Convert.FromBase64String(token.Ciphertext));
        try
        {
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(plain), Convert.FromHexString(token.Hash)))
                throw new CryptographicException();
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    Console.WriteLine($"Linux DataProtection: {tokens.Length} device tokens decrypted and hashes matched");
    return 0;
}
catch
{
    Console.Error.WriteLine("Portable push key verification failed (secret details suppressed)");
    return 1;
}
record Token(string Ciphertext, string Hash);
