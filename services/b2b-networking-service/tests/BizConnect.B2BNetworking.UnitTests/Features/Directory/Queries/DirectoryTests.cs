using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Directory.Queries;

public sealed class DirectoryTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _me = Guid.NewGuid();
    private readonly CompanyView _logistics = new(Guid.NewGuid(), "Logistics Việt", "Vận tải", null, [new IndustryView(Guid.NewGuid(), "Vận tải")]);

    private DirectoryStore Members(bool member = true)
    {
        var store = new DirectoryStore(member);
        store.Companies.AddRange([new CompanyView(_me, "My Corp", null, null, []), _logistics, new CompanyView(Guid.NewGuid(), "Bao Bì Minh Phát", null, null, [])]);
        return store;
    }

    private Task<PagedResult<CompanyView>> Search(SearchCompaniesQuery query, ICurrentActor? actor = null, bool member = true) =>
        new SearchCompaniesQueryHandler(actor ?? TestActor.Owner(_me), Members(member)).Handle(query, default);

    // FN-032-01 Search companies in the association
    [Fact, UnitCase("FN-032-01", "UTCID01", "N", Pre = "Owner is an eligible member; 3 member companies", Input = "no keyword", Return = "2 other companies (caller excluded)")]
    public async Task FN032_01_UTCID01_ListsOtherMembers() => Assert.Equal(2, (await Search(new SearchCompaniesQuery(_tenant))).TotalCount);

    [Fact, UnitCase("FN-032-01", "UTCID02", "N", Pre = "Eligible member", Input = "keyword 'logistics'", Return = "Only Logistics Việt")]
    public async Task FN032_01_UTCID02_FiltersByKeyword() =>
        Assert.Equal("Logistics Việt", Assert.Single((await Search(new SearchCompaniesQuery(_tenant, "logistics"))).Items).DisplayName);

    [Fact, UnitCase("FN-032-01", "UTCID03", "A", Pre = "Company has no active membership", Input = "search the association", Return = "No data",
        Exception = "RequestFailure 403 ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED")]
    public Task FN032_01_UTCID03_NonMemberIsRefused() => Expect.Failure(() => Search(new SearchCompaniesQuery(_tenant), member: false), "ELIGIBLE_TENANT_MEMBERSHIP_REQUIRED");

    [Fact, UnitCase("FN-032-01", "UTCID04", "B", Pre = "Eligible member", Input = "keyword of 201 characters", Return = "No data", Exception = "RequestFailure 400 INVALID_SEARCH_FILTER")]
    public Task FN032_01_UTCID04_KeywordOver200IsRejected() => Expect.Failure(() => Search(new SearchCompaniesQuery(_tenant, new string('k', 201))), "INVALID_SEARCH_FILTER");

    // FN-032-02 View partner company profile
    [Fact, UnitCase("FN-032-02", "UTCID01", "N", Pre = "Eligible member; partner Logistics Việt", Input = "open the partner's profile", Return = "Profile with industry Vận tải")]
    public async Task FN032_02_UTCID01_ShowsPartnerProfile()
    {
        var view = await new GetCompanyDirectoryProfileQueryHandler(TestActor.Owner(_me), Members()).Handle(new GetCompanyDirectoryProfileQuery(_tenant, _logistics.CompanyId), default);

        Assert.Equal("Vận tải", Assert.Single(view.Industries).IndustryName);
    }

    [Fact, UnitCase("FN-032-02", "UTCID02", "A", Pre = "Company not in the directory", Input = "unknown company id", Return = "No data", Exception = "RequestFailure 404 COMPANY_NOT_FOUND")]
    public Task FN032_02_UTCID02_UnknownCompany() => Expect.Failure(
        () => new GetCompanyDirectoryProfileQueryHandler(TestActor.Owner(_me), Members()).Handle(new GetCompanyDirectoryProfileQuery(_tenant, Guid.NewGuid()), default),
        "COMPANY_NOT_FOUND");
}
