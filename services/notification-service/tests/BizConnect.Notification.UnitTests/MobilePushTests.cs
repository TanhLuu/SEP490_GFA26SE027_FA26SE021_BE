using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Infrastructure.Push;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class MobilePushTests
{
    private sealed class Configuration(bool enabled) : IFcmRuntimeConfigurationSource
    {
        public Task<FcmConfigurationView> GetStateAsync(CancellationToken ct) => Task.FromResult(new FcmConfigurationView(false, enabled, "SERVER", null, null, false, null, null));
        public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct) => Task.FromResult(new FcmRuntimeConfiguration(enabled, "", "test", null));
    }
    private const string Fid = "cTestSyntheticFid000001";
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("synthetic value with whitespace")]
    public void Invalid_installation_identifiers_are_rejected(string fid) =>
        Assert.Throws<AdminFault>(() => MobilePushRules.Validate(Guid.NewGuid(), new(fid)));

    [Fact]
    public void Registration_request_does_not_reveal_installation_in_diagnostics()
    {
        MobilePushRules.Validate(Guid.NewGuid(), new(Fid));
        Assert.DoesNotContain(Fid, new RegisterPushDeviceRequest(Fid).ToString());
        Assert.Throws<AdminFault>(() => MobilePushRules.Validate(Guid.Empty, new(Fid)));
        Assert.Throws<AdminFault>(() => MobilePushRules.Validate(Guid.NewGuid(), new(Fid, Guid.Empty)));
    }

    [Theory]
    [InlineData(true, true, false, 0, true)]
    [InlineData(false, true, false, 0, false)]
    [InlineData(true, false, false, 0, false)]
    [InlineData(true, true, true, 0, false)]
    [InlineData(true, true, false, 91, false)]
    public void Delivery_respects_revocation_read_status_preferences_and_stale_devices(bool active, bool unread, bool optedOut, int ageDays, bool expected)
    {
        var account = Guid.NewGuid();
        Assert.Equal(expected, MobilePushRules.Eligible(account, account, active, unread, optedOut, Now.AddDays(-ageDays), Now));
        Assert.False(MobilePushRules.Eligible(Guid.NewGuid(), account, true, true, false, Now, Now));
    }

    [Fact]
    public void Installation_is_encrypted_and_another_key_ring_cannot_decrypt_it()
    {
        var protection = new PushTokenProtection(new EphemeralDataProtectionProvider());
        var ciphertext = protection.Protect(Fid);
        Assert.Equal(Fid, protection.Unprotect(ciphertext));
        Assert.DoesNotContain(Fid, System.Text.Encoding.UTF8.GetString(ciphertext));
        Assert.Throws<CryptographicException>(() => new PushTokenProtection(new EphemeralDataProtectionProvider()).Unprotect(ciphertext));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_configuration_never_calls_Firebase_or_fails_application_startup(bool enabled)
    {
        await using var services = new ServiceCollection().AddSingleton<IFcmRuntimeConfigurationSource>(new Configuration(enabled)).BuildServiceProvider();
        using var transport = new FirebaseMobilePushTransport(services.GetRequiredService<IServiceScopeFactory>());
        var result = await transport.SendAsync(Fid, Guid.NewGuid(), TimeSpan.FromMinutes(1), default);
        Assert.Equal(PushSendStatus.Retry, result.Status);
        Assert.Equal(enabled ? "FCM_NOT_CONFIGURED_OR_UNAVAILABLE" : "FCM_DISABLED", result.Code);
    }

    [Theory]
    [InlineData("BUSINESS_OWNER", "SYSTEM", "COMPANY", true)]
    [InlineData("BUSINESS_OWNER", "CUSTOM", "COMPANY", false)]
    [InlineData("ASSOCIATION_ADMIN", "SYSTEM", "TENANT", false)]
    [InlineData("SUPER_ADMIN", "SYSTEM", "PLATFORM", false)]
    public async Task Push_registration_requires_live_IAM_business_authority(string role, string type, string scope, bool permitted)
    {
        var account = Guid.NewGuid(); var company = Guid.NewGuid();
        using var handler = new Handler(request => request.RequestUri!.AbsolutePath switch {
            "/api/accounts/me" => new {accountId = account, status = "ACTIVE"},
            "/api/accounts/me/company-access" => (object)new {scopeType = scope, scopeId = company, roles = new[] {new {code = role, type}}},
            _ => throw new InvalidOperationException("Unexpected IAM endpoint")
        });
        using var http = new HttpClient(handler);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {["IamIdentity:BaseUrl"] = "https://iam.invalid/"}).Build();
        var request = new DefaultHttpContext().Request;
        request.Path = "/api/notifications/me/push-devices";
        request.Headers.Authorization = "Bearer test-only-synthetic";
        var principal = await new IamNotificationIdentity(http, config, new Host()).Verify(request, default);
        Assert.Equal(permitted, principal?.HasClaim("mobileBusiness", "true") == true);
        Assert.Equal(account.ToString(), principal?.FindFirstValue(ClaimTypes.NameIdentifier));
    }

    private sealed class Handler(Func<HttpRequestMessage, object> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {Content = JsonContent.Create(response(request))});
    }
    private sealed class Host : IWebHostEnvironment
    {
        public string EnvironmentName {get;set;} = "Development";
        public string ApplicationName {get;set;} = "UnitTests";
        public string ContentRootPath {get;set;} = ".";
        public IFileProvider ContentRootFileProvider {get;set;} = new NullFileProvider();
        public string WebRootPath {get;set;} = ".";
        public IFileProvider WebRootFileProvider {get;set;} = new NullFileProvider();
    }
}
