using BizConnect.CompanyMembership.Application.Features.Knowledge;

namespace BizConnect.CompanyMembership.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class KnowledgeWorld
{
    internal readonly FakeCompanyStore Store=new();
    internal readonly TestActor Actor=new();
    internal readonly TestClock Clock=new();
    internal static readonly AssociationKnowledgeOptions Options=new(1024,3,[".txt"],256,TimeSpan.FromMinutes(3),10);
}
