using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Directory.Queries.GetCompanyDirectoryProfile;

public sealed class GetCompanyDirectoryProfileQueryHandlerTests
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

    [Fact]
    public Task UnknownCompany() => Expect.Failure(
        () => new GetCompanyDirectoryProfileQueryHandler(TestActor.Owner(_me), Members()).Handle(new GetCompanyDirectoryProfileQuery(_tenant, Guid.NewGuid()), default),
        "COMPANY_NOT_FOUND");
}
