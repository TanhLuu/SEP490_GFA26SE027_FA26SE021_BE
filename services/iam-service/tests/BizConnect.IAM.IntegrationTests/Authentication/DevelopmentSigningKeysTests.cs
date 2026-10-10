using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.API.Controllers;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authentication;

// Isolated temporary key files and TestServer only; no production startup or database.
public sealed class DevelopmentSigningKeysTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "bizconnect-rsa-tests", Guid.NewGuid().ToString("N"));
    private JwtOptions Options() => new() { DevelopmentKeyDirectory = _directory, KeyId = "test-key" };
    private JwtOptions Resolve(JwtOptions options, string environment = "Development")
        => DevelopmentRsaKeys.Resolve(options, new TestEnvironment { EnvironmentName = environment });

    [Fact]
    public void First_start_creates_strong_matching_keys_and_restart_reuses_them()
    {
        var options = Resolve(Options());
        using var first = new FileRsaSigningKeys(options);
        var original = first.PublicKey.Rsa.ExportSubjectPublicKeyInfo();
        using var restarted = new FileRsaSigningKeys(Resolve(Options()));
        Assert.True(first.PrivateKey.KeySize >= 2048);
        Assert.Equal(original, restarted.PublicKey.Rsa.ExportSubjectPublicKeyInfo());
        var signature = first.PrivateKey.Rsa.SignData([1, 2], HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Assert.True(restarted.PublicKey.Rsa.VerifyData(new byte[] { 1, 2 }, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public async Task Concurrent_startups_use_the_same_persisted_key()
    {
        var keys = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            using var loaded = new FileRsaSigningKeys(Resolve(Options()));
            return Convert.ToBase64String(loaded.PublicKey.Rsa.ExportSubjectPublicKeyInfo());
        })));
        Assert.Single(keys.Distinct());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Non_development_never_generates_keys(string environment)
    {
        var options = Resolve(Options(), environment);
        Assert.False(Directory.Exists(_directory));
        Assert.Throws<InvalidOperationException>(() => new FileRsaSigningKeys(options));
    }

    [Fact]
    public void Explicit_key_paths_are_not_replaced_even_when_missing()
    {
        var options = Options();
        options.PrivateKeyPath = Path.Combine(_directory, "operator-private.pem");
        Assert.Same(options, Resolve(options));
        Assert.Equal("", options.PublicKeyPath);
        Assert.False(Directory.Exists(_directory));
        Assert.Throws<InvalidOperationException>(() => new FileRsaSigningKeys(options));
    }

    [Fact]
    public void Interrupted_public_file_write_recovers_without_rotating_private_key()
    {
        var options = Resolve(Options());
        var original = File.ReadAllBytes(options.PrivateKeyPath);
        File.Delete(options.PublicKeyPath);
        using var keys = new FileRsaSigningKeys(Resolve(Options()));
        Assert.Equal(original, File.ReadAllBytes(options.PrivateKeyPath));
        Assert.True(keys.PublicKey.KeySize >= 2048);
    }

    [Fact]
    public void Missing_private_key_with_existing_public_key_fails_without_rotation()
    {
        var options = Resolve(Options());
        var original = File.ReadAllBytes(options.PublicKeyPath);
        File.Delete(options.PrivateKeyPath);
        Assert.Throws<InvalidOperationException>(() => Resolve(Options()));
        Assert.False(File.Exists(options.PrivateKeyPath));
        Assert.Equal(original, File.ReadAllBytes(options.PublicKeyPath));
    }

    [Fact]
    public async Task Anonymous_jwks_endpoint_returns_only_public_RSA_parameters()
    {
        using var keys = new FileRsaSigningKeys(Resolve(Options()));
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton<IRsaSigningKeys>(keys);
            services.AddControllers().AddApplicationPart(typeof(SigningKeysController).Assembly);
        }).Configure(app => { app.UseRouting(); app.UseEndpoints(endpoints => endpoints.MapControllers()); }));
        using var client = server.CreateClient();
        using var response = await client.GetAsync("/.well-known/jwks.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var key = Assert.Single(json.RootElement.GetProperty("keys").EnumerateArray());
        Assert.Equal(new[] { "alg", "e", "kid", "kty", "n", "use" }, key.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal("test-key", key.GetProperty("kid").GetString());
        Assert.Equal("RS256", key.GetProperty("alg").GetString());
        Assert.Equal("RSA", key.GetProperty("kty").GetString());
    }

    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true); }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SigningKeysTests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
