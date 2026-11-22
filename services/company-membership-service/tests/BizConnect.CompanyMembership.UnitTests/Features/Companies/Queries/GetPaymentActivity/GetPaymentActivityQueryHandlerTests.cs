using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPaymentActivity;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetPaymentActivity;

public sealed class GetPaymentActivityQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();

    private Task<CompanyPaymentActivity?> Handle(Guid companyId) =>
        new GetPaymentActivityQueryHandler(_store).Handle(new(companyId), default);

    [Fact]
    public async Task ReturnsPaymentActivityWhenPresent()
    {
        _store.Seed(new Company
        {
            CompanyId = TestData.CompanyId,
            LegalName = "Acme Corp",
            TaxId = "0101234567",
            Status = CompanyStatus.ACTIVE,
            Version = 1,
            CreatedAt = TestData.Now,
            UpdatedAt = TestData.Now
        });

        var result = await Handle(TestData.CompanyId);

        Assert.NotNull(result);
        Assert.Equal(TestData.CompanyId, result!.ResourceId);
    }

    [Fact]
    public async Task ReturnsNullWhenNotFound()
    {
        var result = await Handle(Guid.NewGuid());

        Assert.Null(result);
    }
}
