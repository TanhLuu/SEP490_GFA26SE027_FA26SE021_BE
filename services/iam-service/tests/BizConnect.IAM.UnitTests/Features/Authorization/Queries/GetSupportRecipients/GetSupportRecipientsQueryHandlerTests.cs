using BizConnect.IAM.Application.Features.Authorization.Queries.GetSupportRecipients;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetSupportRecipients;

public sealed class GetSupportRecipientsQueryHandlerTests
{
    private readonly FakeRoleHolders _holders = new();

    private Task<Guid[]> Recipients(string side, Guid? tenant) =>
        new GetSupportRecipientsQueryHandler(_holders, new FixedClock()).Handle(new(side, tenant), default);

    [Fact]
    public async Task PlatformSideGoesToSuperAdmins()
    {
        var superAdmin = Guid.NewGuid();
        _holders.Holders[("SUPER_ADMIN", null)] = [superAdmin];

        Assert.Equal([superAdmin], await Recipients("SA", null));
        Assert.Equal(("SUPER_ADMIN", ScopeType.PLATFORM), (_holders.Asked!.Value.Role, _holders.Asked.Value.Scope));
    }

    [Fact]
    public async Task AssociationSideGoesToAdministratorsAndSupportStaff()
    {
        var tenant = Guid.NewGuid();
        var admin = Guid.NewGuid();
        var staff = Guid.NewGuid();
        _holders.Holders[("ASSOCIATION_ADMIN", tenant)] = [admin];
        _holders.Holders[("TENANT_SUPPORT_READ", tenant)] = [staff, admin];

        Assert.Equal([admin, staff], await Recipients("AA", tenant));
        Assert.Equal(("ASSOCIATION_ADMIN", ScopeType.TENANT, tenant), (_holders.Asked!.Value.Role, _holders.Asked.Value.Scope, _holders.Asked.Value.Id!.Value));
    }
}
