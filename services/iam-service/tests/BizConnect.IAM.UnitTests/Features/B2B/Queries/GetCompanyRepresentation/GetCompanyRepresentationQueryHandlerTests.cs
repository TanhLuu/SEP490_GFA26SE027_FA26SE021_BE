using BizConnect.IAM.Application.Features.B2B;
using BizConnect.IAM.Application.Features.B2B.Queries.GetCompanyRepresentation;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.B2B.Queries.GetCompanyRepresentation;

public sealed class GetCompanyRepresentationQueryHandlerTests
{
    private sealed class Representation(bool represents) : ICompanyRepresentationReader
    {
        public Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct) =>
            Task.FromResult(new CompanyRepresentation(company, account, represents));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnswersWhetherAccountRepresentsCompany(bool represents)
    {
        var company = Guid.NewGuid();
        var account = Guid.NewGuid();

        var result = await new GetCompanyRepresentationQueryHandler(new Representation(represents)).Handle(new(company, account), default);

        Assert.Equal(new CompanyRepresentation(company, account, represents), result);
    }
}
