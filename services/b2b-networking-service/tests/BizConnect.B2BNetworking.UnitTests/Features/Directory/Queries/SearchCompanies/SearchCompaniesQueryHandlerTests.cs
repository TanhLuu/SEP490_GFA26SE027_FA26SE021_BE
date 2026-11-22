using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Directory.Queries.SearchCompanies;

public sealed class SearchCompaniesQueryHandlerTests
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

    [Fact]
    public async Task ListsOtherMembers() => Assert.Equal(2, (await Search(new SearchCompaniesQuery(_tenant))).TotalCount);
}
