using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class CommunityParticipantNamesTests
{
    [Fact]
    public async Task RosterProjectsNamesWithoutExposingEmailOrVotingChoices()
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var membership = Guid.NewGuid(); var account = Guid.NewGuid();
        var handler = new CommunityParticipantNamesQueryHandler(new Directory(new(membership, company, "An Binh")),
            new Owners(new(company, account, "private@example.invalid", "Nguyen An")));
        var result = Assert.Single(await handler.Handle(new(tenant, new([membership])), default));
        Assert.Equal("An Binh", result.CompanyName); Assert.Equal("Nguyen An", result.AccountName);
        Assert.Equal(account, result.AccountId);
        var json = System.Text.Json.JsonSerializer.Serialize(result);
        Assert.DoesNotContain("private@example.invalid", json);
        Assert.DoesNotContain("VotedAt", json); Assert.DoesNotContain("VotingOptionId", json);
    }
    private sealed class Directory(ParticipantCompany company) : ICommunityParticipantDirectory
    {
        public Task<IReadOnlyList<ParticipantCompany>> ReadAsync(Guid tenant, ParticipantDirectoryRequest request, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ParticipantCompany>>([company]);
    }
    private sealed class Owners(CompanyOwnerRecipient owner) : ICompanyOwnerLookup
    {
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenant, IReadOnlyList<Guid> companies, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>([owner]);
    }
}
