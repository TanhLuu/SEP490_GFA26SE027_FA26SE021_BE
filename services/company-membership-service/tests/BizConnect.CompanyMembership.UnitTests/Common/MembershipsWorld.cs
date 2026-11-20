using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class MembershipsWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal Membership ActiveMember() { TestData.ApprovedBusiness(Store); return TestData.Member(Store); }
    internal MembershipDisplayReaderActions Display() => new(Store,Clock);
}
