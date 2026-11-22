using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeRepresentative : ICompanyRepresentativeLookup
{
    public string? Name { get; set; } = "An Nguyen";
    public Exception? Failure { get; set; }
    public List<Guid> Calls { get; } = [];
    public Task<string?> NameAsync(Guid company,CancellationToken ct) { Calls.Add(company); if(Failure is not null) throw Failure; return Task.FromResult(Name); }
}
