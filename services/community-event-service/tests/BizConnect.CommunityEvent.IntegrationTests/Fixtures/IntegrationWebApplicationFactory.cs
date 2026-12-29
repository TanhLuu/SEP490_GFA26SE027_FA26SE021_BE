using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Infrastructure.External;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Contracts.Iam.V1;
using BizConnect.Persistence;
using Google.Protobuf;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CommunityEvent.IntegrationTests.Fixtures;
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan time) => now += time;
}
public sealed class TestIamHandler : HttpMessageHandler
{
    public Guid Account { get; } = Guid.NewGuid();
    public Guid Company { get; } = Guid.NewGuid();
    public Guid Membership { get; } = Guid.NewGuid();
    public Guid Tenant { get; set; }
    public bool Owner { get; set; }
    /// <summary>Signs in as the association administrator instead of a staff member.</summary>
    public bool Administrator { get; set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        IMessage reply;
        if (request.RequestUri!.AbsolutePath.EndsWith("/GetAccountProfile"))
            reply = new AccountProfileResponse { AccountId = Account.ToString(), Status = "ACTIVE", EmailVerifiedAt = DateTimeOffset.UtcNow.ToString("o") };
        else if (request.RequestUri.AbsolutePath.EndsWith("/GetEffectivePermissions"))
        {
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var input = GetEffectivePermissionsRequest.Parser.ParseFrom(bytes.AsSpan(5).ToArray());
            var permissions = new EffectivePermissionsResponse { ScopeType = input.ScopeType, ScopeId = input.ScopeId, MfaVerified = true };
            if (!Owner && input.ScopeType == "TENANT" && input.ScopeId == Tenant.ToString("D"))
            { permissions.Roles.Add(Administrator ? new RoleItem { Code = "ASSOCIATION_ADMIN", Type = "SYSTEM" } : new RoleItem { Code = "STAFF", Type = "CUSTOM" }); permissions.Permissions.AddRange(CommunityPermissions.All); }
            reply = permissions;
        }
        else if (request.RequestUri.AbsolutePath.EndsWith("/GetCompanyAccess"))
        {
            var company = new CompanyAccessResponse { HasAccess = Owner, ScopeType = "COMPANY", ScopeId = Owner ? Company.ToString() : "" };
            if (Owner) company.Roles.Add(new RoleItem { Code = "BUSINESS_OWNER", Type = "SYSTEM" });
            reply = company;
        }
        else throw new InvalidOperationException("Unexpected IAM RPC.");
        var payload = reply.ToByteArray(); var frame = new byte[payload.Length + 5];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), payload.Length); payload.CopyTo(frame, 5);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = new Version(2, 0), Content = new ByteArrayContent(frame) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        response.TrailingHeaders.Add("grpc-status", "0"); return response;
    }
}
public sealed class TestBoundaries(TestIamHandler iam) : ICommunityPackagePolicy, IEventParticipantBoundary,
    IVotingFeatureGate, IVotingEligibilityProvider, IVotingMembershipResolver, IEventBillingClient, IVenueCodeKey, INoticeAudienceDirectory, INoticeDeliveryClient, IEventFeeRefunds, IEventQuotaPolicy
{
    public byte[] Key { get; } = new byte[32];
    public bool Configured => true;
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult<decimal?>(null);
    public List<NoticeOwner> Owners { get; } = [];
    public int NoticeCalls { get; private set; }
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => Task.CompletedTask;
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => Task.CompletedTask;
    public Task<string> TenantStatusAsync(Guid tenant, CancellationToken ct) => Task.FromResult("ACTIVE");
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(true);
    Task<IReadOnlyList<Guid>> IVotingEligibilityProvider.ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>([iam.Membership]);
    public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
        Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, true, iam.Membership, true));
    Task<VotingMembershipIdentity?> IVotingMembershipResolver.ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
        Task.FromResult<VotingMembershipIdentity?>(new(tenantId, accountId, companyId, iam.Membership));
    public Task CancelUnpaidAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, CancellationToken ct) => Task.CompletedTask;
    public bool CancellationUnavailable { get; set; }
    public Task CancelEventFeesAsync(Guid tenant, Guid eventId, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        CancellationUnavailable ? Task.FromException(new TimeoutException()) : Task.CompletedTask;
    public Task<EventInvoiceRef?> CreateInvoiceAsync(Guid tenant, Guid eventId, string eventTitle, Guid registration, Guid company,
        DateTimeOffset due, decimal amount, CancellationToken ct) => Task.FromResult<EventInvoiceRef?>(new(Guid.NewGuid(), "ISSUED"));
    public Task<EventInvoiceRef?> InvoiceAsync(Guid tenant, Guid registration, CancellationToken ct) => Task.FromResult<EventInvoiceRef?>(null);
    public Task<bool> CanReceiveAsync(Guid tenant, CancellationToken ct) => Task.FromResult(true);
    public Task<IReadOnlyList<EventFeePayment>> PaymentsAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) => Task.FromResult<IReadOnlyList<EventFeePayment>>([]);
    public Task<EventFeePayment> RecordAsync(Guid tenant, Guid registration, Guid account, EventFeeRefundRequest request, CancellationToken ct) =>
        Task.FromResult(new EventFeePayment(registration, Guid.NewGuid(), "INV-TEST", "PAID", 1000m, new(Guid.NewGuid(), 1000m, request.RefundedOn, request.Note, account, DateTimeOffset.UtcNow)));
    public Task<EventFeePayment> RevokeAsync(Guid tenant, Guid registration, Guid account, Guid eventFeeRefundId, string reason, CancellationToken ct) =>
        Task.FromResult(new EventFeePayment(registration, Guid.NewGuid(), "INV-TEST", "PAID", 1000m, null));
    public Task<IReadOnlyList<EventFeeRefundHistoryEntry>> HistoryAsync(Guid tenant, Guid registration, CancellationToken ct) => Task.FromResult<IReadOnlyList<EventFeeRefundHistoryEntry>>([]);
    public Task<NoticeAudiencePage> PageAsync(AssociationNotice notice, int page, Guid? after, CancellationToken ct) => Task.FromResult(new NoticeAudiencePage(Owners.ToArray(), false));
    public Task NotifyAsync(Guid tenant, Guid notice, Guid batch, string title, string body, IReadOnlyList<Guid> accounts, CancellationToken ct)
    { NoticeCalls++; return Task.CompletedTask; }
}
public sealed class IntegrationWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    private readonly RSA rsa = RSA.Create(2048);
    public TestIamHandler Iam { get; } = new();
    public TestClock Clock { get; } = new();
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
        builder.UseSetting("ConnectionStrings:DatabaseAdmin", fixture.Container.GetConnectionString()); builder.UseSetting("Database:AutoMigrate", "true");
        foreach (var key in new[] { "Redis:Cache:Enabled", "Redis:Control:Enabled", "RabbitMQ:Enabled" }) builder.UseSetting(key, "false");
        builder.UseSetting("Jwt:Issuer", "integration-iam"); builder.UseSetting("Jwt:Audience", "integration-client");
        builder.UseSetting("Jwt:KeyId", "integration-key"); builder.UseSetting("Jwt:IamBaseUrl", "https://iam.integration.test/");
        builder.UseSetting("Jwt:PublicKeyPem", rsa.ExportSubjectPublicKeyInfoPem());
        builder.ConfigureTestServices(services =>
        {
            foreach (var d in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<CommunityPublicDbContext>)).ToArray()) services.Remove(d);
            services.RemoveAll<TimeProvider>(); services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IamUserClient>(); services.AddScoped(sp => new IamUserClient(new HttpClient(Iam),
                sp.GetRequiredService<IHttpContextAccessor>(), sp.GetRequiredService<IOptions<JwtOptions>>()));
            var boundaries = new TestBoundaries(Iam);
            CurrentBoundaries = boundaries;
            services.RemoveAll<ICommunityPackagePolicy>(); services.AddSingleton<ICommunityPackagePolicy>(boundaries);
            services.RemoveAll<IEventParticipantBoundary>(); services.AddSingleton<IEventParticipantBoundary>(boundaries);
            services.RemoveAll<IVotingFeatureGate>(); services.AddSingleton<IVotingFeatureGate>(boundaries);
            services.RemoveAll<IVotingEligibilityProvider>(); services.AddSingleton<IVotingEligibilityProvider>(boundaries);
            services.RemoveAll<IVotingMembershipResolver>(); services.AddSingleton<IVotingMembershipResolver>(boundaries);
            services.RemoveAll<IEventBillingClient>(); services.AddSingleton<IEventBillingClient>(boundaries);
            services.RemoveAll<IEventFeeRefunds>(); services.AddSingleton<IEventFeeRefunds>(boundaries);
            services.RemoveAll<IEventQuotaPolicy>(); services.AddSingleton<IEventQuotaPolicy>(boundaries);
            services.RemoveAll<IVenueCodeKey>(); services.AddSingleton<IVenueCodeKey>(boundaries);
            services.RemoveAll<INoticeAudienceDirectory>(); services.AddSingleton<INoticeAudienceDirectory>(boundaries);
            services.RemoveAll<INoticeDeliveryClient>(); services.AddSingleton<INoticeDeliveryClient>(boundaries);
        });
    }
    private TestBoundaries CurrentBoundaries { get; set; } = null!;
    public TestBoundaries External => CurrentBoundaries;
    protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) rsa.Dispose(); }
}
