using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Integration;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class CompanyOwnerReadTests
{
    [Theory]
    [InlineData(false, false, "UNAUTHORIZED")]
    [InlineData(true, false, "FORBIDDEN")]
    public async Task DeniedCallerNeverReadsOwnerData(bool authenticated, bool allowed, string code)
    {
        var lookup = new Lookup(); var auth = new Authorization(allowed);
        var handler = new ListCompanyOwnersQueryHandler(lookup, auth, new Current(authenticated));
        var error = await Assert.ThrowsAsync<IamException>(() => handler.Handle(new(Guid.NewGuid()), default));
        Assert.Equal(code, error.Code); Assert.Equal(0, lookup.Reads);
    }
    [Fact]
    public async Task RequiresPlatformAccountReadPermissionAndOnlyReturnsContactFacts()
    {
        var lookup = new Lookup(); var auth = new Authorization(true); var id = Guid.NewGuid();
        var handler = new ListCompanyOwnersQueryHandler(lookup, auth, new Current(true));
        var contact = Assert.Single(await handler.Handle(new(id), default));
        Assert.Equal(id, lookup.CompanyId);
        Assert.Equal("iam.accounts.read", auth.Permission);
        Assert.Equal(new Scope(ScopeType.PLATFORM, null), auth.Scope);
        Assert.Equal(new CompanyOwnerContact(lookup.AccountId, "Nguyễn An", "owner@example.test", "0901234567", "SUSPENDED", "Lộ mật khẩu"), contact);
    }
    [Fact]
    public async Task EmptyCompanyIdIsRejectedBeforeReadingOwners()
    {
        var lookup = new Lookup();
        var handler = new ListCompanyOwnersQueryHandler(lookup, new Authorization(true), new Current(true));
        var error = await Assert.ThrowsAsync<IamException>(() => handler.Handle(new(Guid.Empty), default));
        Assert.Equal("INVALID_COMPANY_ID", error.Code); Assert.Equal(0, lookup.Reads);
    }
    private sealed class Current(bool authenticated) : ICurrentAccount
    {
        public bool IsAuthenticated => authenticated;
        public Guid AccountId { get; } = Guid.NewGuid();
        public Guid SessionId { get; } = Guid.NewGuid();
    }
    private sealed class Authorization(bool allowed) : IScopedAuthorizationService
    {
        public string? Permission; public Scope? Scope;
        public Task<AuthorizationDecision> AuthorizeAsync(Guid account, Guid session, string permission, Scope scope, CancellationToken ct = default)
        { Permission = permission; Scope = scope; return Task.FromResult(new AuthorizationDecision(allowed, "FORBIDDEN")); }
        public Task<EffectivePermissions> EffectiveAsync(Guid a, Guid s, Scope scope, CancellationToken ct = default) => throw new NotSupportedException();
    }
    private sealed class Lookup : ICompanyOwnerLookup
    {
        public int Reads; public Guid CompanyId; public Guid AccountId = Guid.NewGuid();
        // A suspended owner is still listed so administrators see that only the person is locked.
        public Task<IReadOnlyList<CompanyOwnerAccount>> LookupCompanyAsync(Guid company, CancellationToken ct)
        { Reads++; CompanyId = company; return Task.FromResult<IReadOnlyList<CompanyOwnerAccount>>([new(AccountId, "owner@example.test", "Nguyễn An", "0901234567", "SUSPENDED", "Lộ mật khẩu")]); }
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct) => throw new NotSupportedException();
    }
}
