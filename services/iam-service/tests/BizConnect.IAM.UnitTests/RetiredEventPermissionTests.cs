using BizConnect.IAM.Application.Features.Authorization;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class RetiredEventPermissionTests
{
    [Fact]
    public void AuthorizationCatalogDoesNotRecreateRetiredAiPermissionAndKeepsManualEvents()
    {
        var codes = IamAuthorizationCatalog.Permissions.Select(x => x.Code).ToHashSet();
        Assert.DoesNotContain("COMMUNITY_EVENT_AI_PLAN", codes);
        Assert.Contains("COMMUNITY_EVENT_MANAGE", codes);
        Assert.Contains("COMMUNITY_EVENT_REGISTER", codes);
        Assert.Contains("COMMUNITY_EVENT_CHECKIN", codes);
    }
}
