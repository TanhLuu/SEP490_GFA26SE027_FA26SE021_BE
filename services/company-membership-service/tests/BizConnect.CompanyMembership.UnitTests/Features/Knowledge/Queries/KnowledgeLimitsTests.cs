using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check document limits
public sealed class KnowledgeLimitsTests
{
    private readonly TestActor _actor=new();
    private static readonly AssociationKnowledgeOptions Options=new(1024,3,[".txt"],256,TimeSpan.FromMinutes(3),10);

}
