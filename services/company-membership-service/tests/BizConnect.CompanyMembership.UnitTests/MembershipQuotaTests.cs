using System.Linq.Expressions;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipQuotaTests
{
    private sealed class Policy : IPlatformMembershipQuota
    {
        public decimal? Limit = 2;
        public bool Fails;
        public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Fails
            ? throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE") : Task.FromResult(Limit);
    }
    [Fact]
    public async Task PendingFeeReservesCapacity_OtherTenantAndSuspendedAreExcluded_ZeroAndDependencyFailureDeny()
    {
        var tenant = Guid.NewGuid(); var policy = new Policy(); var store = new MemoryStore();
        store.Entities.Add(new Membership { TenantId = tenant, Status = MembershipStatus.ACTIVE });
        store.Entities.Add(new Membership { TenantId = Guid.NewGuid(), Status = MembershipStatus.ACTIVE });
        store.Entities.Add(new Membership { TenantId = tenant, Status = MembershipStatus.SUSPENDED });
        var guard = new MembershipQuotaGuard(store, policy);
        await guard.EnsureAvailableAsync(tenant, default);
        store.Entities.Add(new Membership { TenantId = tenant, Status = MembershipStatus.PENDING_FEE });
        Assert.Equal("MEMBERSHIP_QUOTA_EXCEEDED", (await Assert.ThrowsAsync<BusinessException>(() => guard.EnsureAvailableAsync(tenant, default))).Code);
        ((Membership)store.Entities.Last()).Status = MembershipStatus.ACTIVE;
        Assert.Equal("MEMBERSHIP_QUOTA_EXCEEDED", (await Assert.ThrowsAsync<BusinessException>(() => guard.EnsureAvailableAsync(tenant, default))).Code);
        policy.Limit = null; await guard.EnsureAvailableAsync(tenant, default);
        policy.Limit = 0;
        Assert.Equal("MEMBERSHIP_QUOTA_EXCEEDED", (await Assert.ThrowsAsync<BusinessException>(() => guard.EnsureAvailableAsync(Guid.NewGuid(), default))).Code);
        policy.Fails = true;
        Assert.Equal("PLATFORM_QUOTA_UNAVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => guard.EnsureAvailableAsync(tenant, default))).Code);
    }
    private sealed class Env : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Http : HttpMessageHandler
    {
        public Guid Tenant; public string? Token; public string? Path; public bool Expired; public bool Operational = true;
        public string Code = "ACTIVE_MEMBERS"; public decimal? Limit = 5;
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Token = request.Headers.Authorization!.Parameter; Path = request.RequestUri!.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(Status) { Content = JsonContent.Create(new
            { tenantId = Tenant, code = Code, operational = Operational, limitValue = Limit,
              evaluatedAt = DateTimeOffset.UtcNow.AddSeconds(-1), validUntil = DateTimeOffset.UtcNow.AddSeconds(Expired ? -1 : 5) }) });
        }
    }
    [Fact]
    public async Task SignedQuotaQuery_PinsAudienceSubjectScopeTenant_AndRejectsWrongTenantExpiredOrInactivePolicy()
    {
        using var rsa = RSA.Create(2048); var tenant = Guid.NewGuid(); var handler = new Http { Tenant = tenant };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["PlatformQuotas:BaseUrl"] = "http://localhost:5201/", ["IamCompanyServiceAuthentication:Issuer"] = "issuer",
          ["IamCompanyServiceAuthentication:KeyId"] = "company-key", ["IamCompanyServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem() }).Build();
        using var client = new PlatformMembershipQuotaClient(new HttpClient(handler), config, new Env(), TimeProvider.System);
        Assert.Equal(5, await client.LimitAsync(tenant, default));
        var token = new JsonWebToken(handler.Token!);
        Assert.Equal("company-membership-service", token.Subject); Assert.Contains("platform-tenant-service", token.Audiences);
        Assert.Equal("platform.quota.read", token.GetClaim("scope").Value); Assert.Equal(tenant.ToString("D"), token.GetClaim("tenant_id").Value);
        Assert.EndsWith($"/{tenant:D}/ACTIVE_MEMBERS", handler.Path);
        var verified = await new JsonWebTokenHandler().ValidateTokenAsync(handler.Token, new TokenValidationParameters
        { ValidateIssuer = true, ValidIssuer = "issuer", ValidateAudience = true, ValidAudience = "platform-tenant-service", ValidateLifetime = true,
          IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = "company-key" }, ValidAlgorithms = [SecurityAlgorithms.RsaSha256] });
        Assert.True(verified.IsValid);
        handler.Tenant = Guid.NewGuid(); Assert.Equal(503, (await Assert.ThrowsAsync<BusinessException>(() => client.LimitAsync(tenant, default))).Status);
        handler.Tenant = tenant; handler.Expired = true; Assert.Equal(503, (await Assert.ThrowsAsync<BusinessException>(() => client.LimitAsync(tenant, default))).Status);
        handler.Expired = false; handler.Operational = false; Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => client.LimitAsync(tenant, default))).Status);
    }
    [Fact]
    public async Task MissingAiAllowanceDisablesQuestionsWhileOtherQuotasKeepTheirUnlimitedMeaning()
    {
        using var rsa = RSA.Create(2048); var tenant = Guid.NewGuid();
        var handler = new Http { Tenant = tenant, Code = "AI_QUESTIONS_PER_MEMBER_MONTH", Limit = null };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["PlatformQuotas:BaseUrl"] = "http://localhost:5201/", ["IamCompanyServiceAuthentication:Issuer"] = "issuer",
          ["IamCompanyServiceAuthentication:KeyId"] = "company-key", ["IamCompanyServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem() }).Build();
        using var client = new PlatformMembershipQuotaClient(new HttpClient(handler), config, new Env(), TimeProvider.System);
        Assert.Equal(0, await client.AiQuestionsAsync(tenant, default));
        handler.Limit = 12; Assert.Equal(12, await client.AiQuestionsAsync(tenant, default));
        handler.Operational = false; Assert.Equal(0, await client.AiQuestionsAsync(tenant, default));
        handler.Operational = true; handler.Status = HttpStatusCode.ServiceUnavailable;
        Assert.Equal("PLATFORM_QUOTA_UNAVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => client.AiQuestionsAsync(tenant, default))).Code);
        handler.Status = HttpStatusCode.OK; handler.Expired = true;
        Assert.Equal("PLATFORM_QUOTA_UNAVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => client.AiQuestionsAsync(tenant, default))).Code);
        handler.Expired = false; handler.Code = "ACTIVE_MEMBERS"; handler.Limit = null;
        Assert.Null(await client.LimitAsync(tenant, default));
    }

    private sealed class MemoryStore : ICompanyStore
    {
        public List<object> Entities { get; } = [];
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => throw new NotImplementedException();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct) => throw new NotImplementedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => Task.FromResult(Entities.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => Task.FromResult<IReadOnlyList<T>>(Entities.OfType<T>().Where(predicate.Compile()).ToArray());
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public void Add<T>(T entity) where T : class => Entities.Add(entity);
        public void Remove<T>(T entity) where T : class { }
        public void Touch(IVersionedEntity entity) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    }
}
