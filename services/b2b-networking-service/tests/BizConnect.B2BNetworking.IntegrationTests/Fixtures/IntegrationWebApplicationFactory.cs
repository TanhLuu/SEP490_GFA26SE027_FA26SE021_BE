using BizConnect.B2BNetworking.Application.Features.Meetings;
using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.API.Security;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.Contracts.Iam.V1;
using BizConnect.Persistence;
using Google.Protobuf;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.B2BNetworking.IntegrationTests.Fixtures;

public sealed class TestClock : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UtcNow;
    public void Advance(TimeSpan time) => UtcNow += time;
}

public sealed class TestIamHandler : HttpMessageHandler
{
    public Guid Account { get; } = Guid.NewGuid();
    public Guid Company { get; } = Guid.NewGuid();
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        IMessage reply;
        if (request.RequestUri!.AbsolutePath.EndsWith("/GetAccountProfile"))
            reply = new AccountProfileResponse { AccountId = Account.ToString(), Status = "ACTIVE", EmailVerifiedAt = DateTimeOffset.UtcNow.ToString("o") };
        else if (request.RequestUri.AbsolutePath.EndsWith("/GetCompanyAccess"))
        {
            var company = new CompanyAccessResponse { HasAccess = true, ScopeType = "COMPANY", ScopeId = Company.ToString() };
            company.Roles.Add(new RoleItem { Code = "BUSINESS_OWNER", Type = "SYSTEM" }); reply = company;
        }
        else throw new InvalidOperationException("Unexpected IAM RPC.");
        var payload = reply.ToByteArray(); var frame = new byte[payload.Length + 5];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), payload.Length); payload.CopyTo(frame, 5);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = new Version(2, 0), Content = new ByteArrayContent(frame) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        response.TrailingHeaders.Add("grpc-status", "0"); return Task.FromResult(response);
    }
}

public sealed class TestBoundaries : ICompanyAuthority, IB2BPackageAccess, IMemberBenefitBoundary, IB2BMatchingAiClient,
    ICompanyRepresentativeDirectory, IMeetingParticipantVerifier
{
    private int consumed;
    public int Consumed => consumed;
    private readonly Guid partner = Guid.NewGuid();
    public Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct) => Task.FromResult(true);
    public Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CompanyRepresentative>>([new(company, partner, "Partner")]);
    public int AiCalls { get; private set; }
    public int Releases { get; private set; }
    public Task<bool> RefreshAsync(Guid company, CancellationToken ct) => Task.FromResult(true);
    public Task RefreshDirectoryAsync(Guid? tenant, CancellationToken ct) => Task.CompletedTask;
    public Task RequireAsync(object request, CancellationToken ct) => Task.CompletedTask;
    public Task RequireCompanyAsync(Guid company, CancellationToken ct) => Task.CompletedTask;
    public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct) => Task.FromResult(true);
    public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct) {
        Interlocked.Increment(ref consumed);
        return Task.FromResult(new MemberBenefitResult(true, null, 0, null, null));
    }
    public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) { Releases++; return Task.CompletedTask; }
    public System.Collections.Concurrent.ConcurrentDictionary<Guid, string> RefusedCompanies { get; } = new();
    public System.Collections.Concurrent.ConcurrentDictionary<Guid, IReadOnlyList<string>> Registered { get; } = new();
    public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct)
    {
        if (RefusedCompanies.TryGetValue(company, out var refusal)) throw new RequestFailure(403, refusal);
        Registered[company] = references;
        return Task.CompletedTask;
    }
    public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct)
    { AiCalls++; throw new RequestFailure(503, "AI_MATCHING_UNAVAILABLE"); }
}

public sealed class IntegrationWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    private readonly RSA rsa = RSA.Create(2048);
    public TestIamHandler Iam { get; } = new();
    public TestClock Clock { get; } = new();
    public TestBoundaries External { get; } = new();
    public string AccessToken()
    {
        var now = DateTimeOffset.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("integration-iam", "integration-client",
            new[] { new Claim("sub", Iam.Account.ToString()), new Claim("sid", Guid.NewGuid().ToString()),
                new Claim("sst", Guid.NewGuid().ToString()), new Claim("jti", Guid.NewGuid().ToString()),
                new Claim("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64) },
            now.UtcDateTime, now.AddMinutes(10).UtcDateTime,
            new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = "integration-key" }, SecurityAlgorithms.RsaSha256)));
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
        builder.UseSetting("Database:AutoMigrate", "true");
        foreach (var key in new[] { "Redis:Cache:Enabled", "Redis:Control:Enabled", "RabbitMQ:Enabled", "PartnerRecommendations:Enabled" }) builder.UseSetting(key, "false");
        builder.UseSetting("B2BUserAuthentication:Issuer", "integration-iam"); builder.UseSetting("B2BUserAuthentication:Audience", "integration-client");
        builder.UseSetting("B2BUserAuthentication:KeyId", "integration-key"); builder.UseSetting("B2BUserAuthentication:IamBaseUrl", "https://iam.integration.test/");
        builder.UseSetting("B2BUserAuthentication:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        builder.ConfigureTestServices(services =>
        {
            foreach (var d in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<B2BNetworkingDbContext>)).ToArray()) services.Remove(d);
            services.RemoveAll<IClock>(); services.AddSingleton<IClock>(Clock);
            services.RemoveAll<IamUserAuthority>(); services.AddScoped(sp => new IamUserAuthority(new HttpClient(Iam), sp.GetRequiredService<IConfiguration>()));
            services.RemoveAll<IMeetingParticipantVerifier>(); services.AddSingleton<IMeetingParticipantVerifier>(External);
            services.RemoveAll<ICompanyRepresentativeDirectory>(); services.AddSingleton<ICompanyRepresentativeDirectory>(External);
            services.RemoveAll<ICompanyAuthority>(); services.AddSingleton<ICompanyAuthority>(External);
            services.RemoveAll<IB2BPackageAccess>(); services.AddSingleton<IB2BPackageAccess>(External);
            services.RemoveAll<IMemberBenefitBoundary>(); services.AddSingleton<IMemberBenefitBoundary>(External);
            services.RemoveAll<IB2BMatchingAiClient>(); services.AddSingleton<IB2BMatchingAiClient>(External);
            services.RemoveAll<IMatchingAvailability>(); services.AddSingleton<IMatchingAvailability, MatchingAvailability>();
        });
    }
    protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) rsa.Dispose(); }
}
