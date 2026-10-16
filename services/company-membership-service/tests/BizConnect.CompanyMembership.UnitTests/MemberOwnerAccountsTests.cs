using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MemberOwnerAccountsTests
{
    [Fact]
    public async Task Notification_recipients_are_deduplicated_and_paginated_by_active_companies()
    {
        var tenant = Guid.NewGuid();
        var reader = new Reader();
        var result = await new GetMemberOwnerAccountsQueryHandler(reader, new Owners())
            .Handle(new(tenant, 2), default);
        Assert.Equal(tenant, result.TenantId);
        Assert.Equal(100, reader.Skip);
        Assert.Equal(101, reader.Take);
        Assert.Equal(2, result.Page);
        Assert.True(result.HasMore);
        Assert.Single(result.AccountIds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10001)]
    public async Task Invalid_page_is_rejected_before_reading_members(int page)
    {
        var reader = new Reader();
        await Assert.ThrowsAsync<BusinessException>(() => new GetMemberOwnerAccountsQueryHandler(reader, new Owners())
            .Handle(new(Guid.NewGuid(), page), default));
        Assert.Equal(0, reader.Take);
    }

    [Fact]
    public async Task Survey_notifications_forward_package_filter_without_broadening_audience()
    {
        var reader = new Reader(); var package = Guid.NewGuid();
        var result = await new GetMemberOwnerAccountsQueryHandler(reader, new Owners())
            .Handle(new(Guid.NewGuid(), 1, [package]), default);
        Assert.Equal(package, Assert.Single(reader.PackageIds!));
        Assert.Equal(100, result.CompanyIds!.Count);
    }

    private sealed class Owners : ICompanyOwnerLookup
    {
        private readonly Guid owner = Guid.NewGuid();
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenant, IReadOnlyList<Guid> companies, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>(companies.Select(x => new CompanyOwnerRecipient(x, owner, "synthetic@example.invalid", "Test")).ToArray());
    }

    private sealed class Reader : ICommunityLookupReader
    {
        public IReadOnlyList<Guid>? PackageIds;
        public int Skip { get; private set; }
        public int Take { get; private set; }
        public Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant, int skip, int take, CancellationToken ct, IReadOnlyList<Guid>? packageIds = null)
        {
            Skip = skip; Take = take; PackageIds = packageIds;
            return Task.FromResult<IReadOnlyList<Guid>>(Enumerable.Range(0, take).Select(_ => Guid.NewGuid()).ToArray());
        }
        public Task<MembershipContext> ContextAsync(Guid tenant, Guid company, CancellationToken ct) => throw new NotSupportedException();
        public Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct) => throw new NotSupportedException();
        public Task<EligibilityResult> EligibilityAsync(Guid tenant, EligibilityInput input, CancellationToken ct) => throw new NotSupportedException();
    }
}
