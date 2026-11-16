using BizConnect.IAM.Application.Features.Authorization;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization;

/// <summary>The three SYSTEM roles are shown to administrators with a readable name and description.</summary>
public sealed class SystemRoleCatalogTests
{
    [Fact]
    public void Every_system_role_has_a_name_and_description_other_than_its_code()
    {
        Assert.Equal(["SUPER_ADMIN", "ASSOCIATION_ADMIN", "BUSINESS_OWNER"], IamAuthorizationCatalog.SystemRoles);
        Assert.All(IamAuthorizationCatalog.SystemRoleDefinitions, role =>
        {
            Assert.False(string.IsNullOrWhiteSpace(role.Description));
            Assert.NotEqual(role.Code, role.Name);
            Assert.InRange(role.Name.Length, 1, 150);
        });
    }
}
