using System.Collections.Concurrent;
using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;

namespace BizConnect.CompanyMembership.IntegrationTests.Fixtures;

public sealed record RegisteredIdentity(VerifiedAccount Account, Func<string, Guid?, IamScope> ScopeResolver, bool OwnsCompany = false);

public sealed class TestIamIdentity : IIamIdentity
{
    private static readonly ConcurrentDictionary<string, RegisteredIdentity> Identities = new(StringComparer.Ordinal);

    public static string Register(VerifiedAccount account, Func<string, Guid?, IamScope> scopeResolver, bool ownsCompany = false)
    {
        var token = "test_token_" + Guid.NewGuid().ToString("N");
        Identities[token] = new RegisteredIdentity(account, scopeResolver, ownsCompany);
        return token;
    }

    public static string RegisterAssociationAdmin(Guid tenantId, Guid? accountId = null)
    {
        var accId = accountId ?? Guid.NewGuid();
        return Register(
            new VerifiedAccount(accId, true),
            (scopeType, scopeId) => new IamScope(scopeType, scopeId,
                scopeType == "TENANT" && scopeId == tenantId ? [new IamRole("ASSOCIATION_ADMIN", "SYSTEM")] : [])
        );
    }

    public static string RegisterStaff(Guid tenantId, Guid? accountId = null)
    {
        var accId = accountId ?? Guid.NewGuid();
        return Register(
            new VerifiedAccount(accId, true),
            (scopeType, scopeId) => new IamScope(scopeType, scopeId,
                scopeType == "TENANT" && scopeId == tenantId ? [new IamRole("STAFF", "CUSTOM")] : [])
        );
    }

    public static string RegisterBusinessOwner(Guid companyId, Guid? accountId = null)
    {
        var accId = accountId ?? Guid.NewGuid();
        return Register(
            new VerifiedAccount(accId, true),
            (scopeType, scopeId) => new IamScope(scopeType, scopeId,
                scopeType == "COMPANY" && scopeId == companyId ? [new IamRole("BUSINESS_OWNER", "SYSTEM")] : []),
            ownsCompany: true
        );
    }

    public static void Clear() => Identities.Clear();

    public Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct)
    {
        if (Identities.TryGetValue(bearer, out var registered))
            return Task.FromResult(registered.Account);

        throw new BusinessException(401, "UNAUTHORIZED");
    }

    public Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct)
    {
        if (Identities.TryGetValue(bearer, out var registered))
            return Task.FromResult(registered.ScopeResolver(scopeType, scopeId));

        return Task.FromResult(new IamScope(scopeType, scopeId, []));
    }

    public Task<bool> HasCompanyAccessAsync(string bearer, CancellationToken ct) =>
        Task.FromResult(Identities.TryGetValue(bearer, out var registered) && registered.OwnsCompany);
}

public sealed class TestTargetTenantValidation : ITargetTenantValidation
{
    public Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult(TargetTenantState.ACTIVE);
}

public sealed class TestPlatformMembershipQuota : IPlatformMembershipQuota
{
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult<decimal?>(null);
    public Task<bool> AiAssistantEnabledAsync(Guid tenant, CancellationToken ct) => Task.FromResult(true);
}

public sealed class TestBillingMembershipFeeClient : IBillingMembershipFeeClient
{
    private readonly ConcurrentDictionary<Guid, BillingInvoiceReference> invoices = new();
    private int createCalls;
    public int CreateCalls => Volatile.Read(ref createCalls);

    public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        Interlocked.Increment(ref createCalls);
        var invoice = new BillingInvoiceReference(
            Guid.NewGuid(),
            request.TenantId,
            "MEMBERSHIP_FEE",
            request.MembershipFeeObligationId,
            "COMPANY",
            request.CompanyId,
            "TENANT",
            request.TenantId,
            request.DueAt,
            "ISSUED");
        invoices[request.MembershipFeeObligationId] = invoice;
        return Task.FromResult(invoice);
    }

    public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) =>
        Task.FromResult(invoices.GetValueOrDefault(obligationId));

    /// <summary>Billing received the money: the invoice of this purchase is paid.</summary>
    public BillingInvoiceReference Pay(Guid obligationId) => invoices[obligationId] = invoices[obligationId] with { Status = "PAID" };

    public Task<bool> CanReceiveAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(true);

    public Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct) =>
        Task.CompletedTask;
}

/// <summary>Keeps uploaded files in memory; the production adapter needs a configured folder.</summary>
public sealed class TestDocumentStorage : IDocumentStorage
{
    private readonly ConcurrentDictionary<string, (byte[] Bytes, string ContentType)> files = new(StringComparer.Ordinal);

    public async Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        var key = $"{kind}-{id:N}-{Guid.NewGuid():N}.bin";
        files[key] = (buffer.ToArray(), contentType);
        return new(key, contentType, Convert.ToHexString(SHA256.HashData(buffer.ToArray())).ToLowerInvariant());
    }

    public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) =>
        Task.FromResult(new DocumentDownload(files[key].Bytes, files[key].ContentType, fileName));

    public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct)
    {
        files.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}

/// <summary>Stands in for IAM: every company has one owner to reach.</summary>
public sealed class TestCompanyOwners : ICompanyOwnerLookup
{
    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>(companyIds.Select(id => new CompanyOwnerRecipient(id, Guid.NewGuid(), "owner@integration.test", "Chủ doanh nghiệp")).ToArray());
}
