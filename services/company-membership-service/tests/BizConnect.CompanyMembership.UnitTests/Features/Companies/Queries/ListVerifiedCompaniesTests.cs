using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

// FN-021-01 Look up approved company profiles (SA)
public sealed class ListVerifiedCompaniesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();

}
