using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Queries.LookupCompanies;

public sealed class LookupCompaniesQueryHandlerTests
{
    private readonly MembershipInvitationsWorld _w = new();
    private FakeProjections Owners() => _owners ??= new(_w.Store);
    private FakeProjections? _owners;

    private Task<MembershipPage<CompanyLookupItem>> Lookup(string search, int page = 1, int size = 10) =>
        new LookupCompaniesQueryHandler(_w.Store, _w.Actor, _w.Clock, Owners(), _w.Store).Handle(new(TestData.TenantId, search, page, size), default);

    [Fact]
    public async Task ShortSearchDoesNotEnumerateDirectory()
    {
        await Expect.Failure(() => Lookup("a"), "INVALID_SEARCH");
        Assert.Empty(Owners().OwnerCalls);
        Assert.Equal(0, _w.Store.Reads);
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Lookup("Acme", page: 0), "INVALID_PAGINATION");
    }
}
