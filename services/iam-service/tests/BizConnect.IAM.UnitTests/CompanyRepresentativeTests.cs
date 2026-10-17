using BizConnect.IAM.Application.Integration;
using BizConnect.IAM.Application.Common;
using System.Text.Json;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class CompanyRepresentativeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ReturnsOnlyCurrentUnambiguousNameWithoutAnyAccountContacts(int count)
    {
        var lookup = new Lookup(count); var company = Guid.NewGuid();
        var handler = new CompanyRepresentativeQueryHandler(lookup);
        var result = await handler.Handle(new(company), default);
        Assert.Equal(company, lookup.Company);
        Assert.Equal(count == 1 ? "Tên hiện tại" : null, result.DisplayName);
        var json = JsonSerializer.Serialize(result);
        Assert.DoesNotContain("private@example.test", json);
        Assert.DoesNotContain("0901234567", json);
        Assert.DoesNotContain("AccountId", json);
    }
    [Fact]
    public async Task RejectsEmptyCompanyBeforeReadingIdentity()
    {
        var lookup = new Lookup(1);
        Assert.Equal("INVALID_COMPANY_ID", (await Assert.ThrowsAsync<IamException>(() =>
            new CompanyRepresentativeQueryHandler(lookup).Handle(new(Guid.Empty), default))).Code);
        Assert.Null(lookup.Company);
    }
    private sealed class Lookup(int count) : ICompanyOwnerLookup
    {
        public Guid? Company;
        public Task<IReadOnlyList<CompanyOwnerAccount>> LookupCompanyAsync(Guid company, CancellationToken ct)
        {
            Company = company;
            return Task.FromResult<IReadOnlyList<CompanyOwnerAccount>>(Enumerable.Range(0, count)
                .Select(_ => new CompanyOwnerAccount(Guid.NewGuid(), "private@example.test", "Tên hiện tại", "0901234567", "ACTIVE", null)).ToArray());
        }
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct) => throw new NotSupportedException();
    }
}
