using BizConnect.CommunityEvent.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Surveys;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class SurveyAudienceDirectoryTests
{
    [Fact]
    public async Task Package_filter_and_tenant_are_preserved_when_loading_eligible_companies()
    {
        var tenant = Guid.NewGuid(); var package = Guid.NewGuid(); var company = Guid.NewGuid();
        using var handler = new Handler(request => {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Contains($"/tenants/{tenant:D}/", request.RequestUri!.AbsolutePath);
            Assert.Contains($"packageIds={package:D}", request.RequestUri.Query);
            return new {tenantId = tenant, page = 1, companyIds = new[] {company}, accountIds = new[] {Guid.NewGuid()}, hasMore = false};
        });
        using var http = new HttpClient(handler);
        var directory = Directory(http);
        var survey = Survey.Create(tenant, Guid.NewGuid(), "Feedback", null, false, null, null,
            [new(SurveyAudienceType.MEMBERSHIP_PACKAGE, package)], [], DateTimeOffset.UtcNow);
        Assert.Equal(company, Assert.Single(await directory.CompaniesAsync(survey, default)));
    }

    [Fact]
    public async Task Foreign_tenant_response_cannot_be_used_for_statistics_or_notifications()
    {
        using var handler = new Handler(_ => new {tenantId = Guid.NewGuid(), page = 1, companyIds = new[] {Guid.NewGuid()}, accountIds = new[] {Guid.NewGuid()}, hasMore = false});
        using var http = new HttpClient(handler);
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Feedback", null, false, null, null,
            [new(SurveyAudienceType.ALL_MEMBERS)], [], DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Directory(http).CompaniesAsync(survey, default));
    }

    [Fact]
    public void Notification_batch_key_is_stable_and_different_for_each_page()
    {
        var id = Guid.NewGuid();
        Assert.Equal(SurveyAnnouncementDispatcher.BatchId(id, 1), SurveyAnnouncementDispatcher.BatchId(id, 1));
        Assert.NotEqual(SurveyAnnouncementDispatcher.BatchId(id, 1), SurveyAnnouncementDispatcher.BatchId(id, 2));
    }

    private static SurveyAudienceDirectory Directory(HttpClient http)
    {
        using var key = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["CompanyMembership:BaseUrl"] = "https://company.test/", ["CompanyMembership:AllowedAuthority"] = "company.test",
            ["CommunityLookupServiceAuthentication:Issuer"] = "test-community", ["CommunityLookupServiceAuthentication:KeyId"] = "test-key",
            ["CommunityLookupServiceAuthentication:PrivateKeyPem"] = key.ExportPkcs8PrivateKeyPem()
        }).Build();
        var env = new Environment();
        var tokens = new CommunityPrivateClient(http, new HttpContextAccessor(), config, env,
            new ClaimsCurrentActor(new ClaimsPrincipal()), TimeProvider.System);
        return new(new Factory(http), tokens, config, env);
    }
    private sealed class Factory(HttpClient http) : IHttpClientFactory { public HttpClient CreateClient(string name) => http; }
    private sealed class Handler(Func<HttpRequestMessage, object> result) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {Content = JsonContent.Create(result(request))});
    }
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
