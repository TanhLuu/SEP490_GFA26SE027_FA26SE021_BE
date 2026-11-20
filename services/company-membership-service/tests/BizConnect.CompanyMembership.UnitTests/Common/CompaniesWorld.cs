using BizConnect.CompanyMembership.Application.Features.Companies;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class CompaniesWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal CompanyProfileActions Actions() => new(Store,Actor,Clock,new FakeCompanyDirectory(Store));
}
