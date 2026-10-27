using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;
public sealed class BusinessPostP2PTests
{
    private sealed record Actor(Guid? AccountId, Guid? CompanyId, string? Role, string? ScopeType, Guid? TenantId,
        IReadOnlySet<string> Permissions) : ICurrentActor;
    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("CUSTOM")]
    [InlineData("SUPER_ADMIN")]
    public void AdministratorsCannotActAsTheCompanyOwnerEvenWithFormerPermissions(string role)
    {
        var company = Guid.NewGuid();
        var actor = new Actor(Guid.NewGuid(), company, role, "TENANT", Guid.NewGuid(), new HashSet<string> { "B2B_OPPORTUNITY_MANAGE", "B2B_INTRODUCTION_MANAGE" });
        Assert.Equal(403, Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(actor, company)).Status);
        Assert.Throws<NetworkingRuleViolation>(() => BusinessIntroduction.Send("ASSOCIATION", Guid.NewGuid(), company, Guid.NewGuid(), null, null, DateTimeOffset.UtcNow));
    }
}
