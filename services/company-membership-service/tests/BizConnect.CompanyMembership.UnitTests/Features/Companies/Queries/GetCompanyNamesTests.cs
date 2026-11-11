using BizConnect.Testing;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

public sealed class GetCompanyNamesTests
{
    private readonly CompaniesWorld _world = new();

    private GetCompanyNamesQueryHandler Handler() => new(_world.Actor, new FakeCompanyDirectory(_world.Store));
}
