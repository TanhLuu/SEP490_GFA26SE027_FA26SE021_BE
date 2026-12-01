using BizConnect.PlatformTenant.Application.Policies;

namespace BizConnect.PlatformTenant.UnitTests.Common;

// Fresh per test instance; this fixture only builds data and handwritten ports.
internal sealed class AssociationVerificationWorld
{
    internal readonly FakeLegalStore Store = new();
    internal readonly FakePrivateFiles Files = new();
    internal readonly FakeDocumentCatalog Catalog = new();
    internal readonly TestAccount Actor = new() { IsSuperAdmin = false, Roles = ["ASSOCIATION_ADMIN"] };
    internal readonly TestClock Clock = new();
    internal TenantAccessPolicy Access() => new(Actor);
}
