using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class TestAccount : ICurrentAccount
{
    public bool IsAuthenticated { get; set; } = true;
    public bool IsSuperAdmin { get; set; } = true;
    public Guid? AccountId { get; set; } = TestData.AccountId;
    public Guid? TenantId { get; set; } = TestData.TenantId;
    public Guid? CompanyId { get; set; } = TestData.CompanyId;
    public string? IpAddress => "127.0.0.1";
    public IReadOnlyCollection<string> Roles { get; set; } = ["SUPER_ADMIN"];
    public HashSet<string> Granted { get; } = [];
    public IReadOnlyCollection<string> Permissions => Granted;
    public bool HasPermission(string permission) => Granted.Contains(permission);
}
