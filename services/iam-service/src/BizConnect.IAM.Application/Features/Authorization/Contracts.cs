using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Authorization;

public sealed record Scope(ScopeType Type, Guid? Id);
public sealed record AuthorizationDecision(bool Allowed, string Reason);
/// <summary>A role effective in the evaluated scope; <c>Name</c> is what the account sees (an association names its own roles).</summary>
public sealed record EffectiveRole(string Code, string Type, string? Name = null);
public sealed record EffectivePermissions(ScopeType ScopeType, Guid? ScopeId, IReadOnlyList<EffectiveRole> Roles,
    IReadOnlyList<string> Permissions, bool MfaVerified);
public sealed record PermissionView(string Code, string Name, string? Description, string ServiceName,
    bool IsCustomAssignable, IReadOnlyList<ScopeType> AllowedScopes, string Status);
/// <summary>ActiveHolders: accounts currently holding the role (filled by the role list and the role detail).</summary>
public sealed record RoleView(Guid RoleId, string Code, string Name, string? Description, string RoleType,
    OwnerScopeType OwnerScopeType, Guid? OwnerScopeId, string Status, long Version, int? ActiveHolders = null);
public sealed record AssignmentView(Guid AssignmentId, Guid AccountId, Guid RoleId, ScopeType TargetScopeType,
    Guid? TargetScopeId, string Status, DateTimeOffset EffectiveFrom, DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt, Guid? RevokedByAccountId, string? RevokeReason, string GrantSourceType, long Version,
    string? AccountName = null, string? RoleName = null, string? RevokedByAccountName = null,
    bool? AwaitingFirstPassword = null);
public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);
public sealed class CreateRoleRequest
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public OwnerScopeType OwnerScopeType { get; init; }
    public Guid? OwnerScopeId { get; init; }
    /// <summary>Permissions granted in the same transaction, so a failed grant never leaves an empty role behind.</summary>
    public List<string>? PermissionCodes { get; init; }
}
public class VersionRequest { public long? Version { get; init; } }
public sealed class UpdateRoleRequest : VersionRequest
{
    public string Name { get; init; } = "";
    public string? Description { get; init; }
}
public sealed class RolePermissionsRequest : VersionRequest { public List<string> PermissionCodes { get; init; } = new(); }
public sealed class RevokeRoleRequest : VersionRequest { public string? Reason { get; init; } }
/// <summary>Trusted internal command. External event adapters map fixed contracts to this type; never deserialize frontend input into it.</summary>
public sealed record SystemRoleGrant(Guid AccountId, string RoleCode, ScopeType TargetScopeType,
    Guid? TargetScopeId, RoleGrantSourceType Source, Guid? SourceId = null,
    DateTimeOffset? EffectiveFrom = null, DateTimeOffset? ExpiresAt = null);
/// <summary>Name and Description are what administrators read when choosing permissions; IAM keeps them in sync.</summary>
public sealed record PermissionDefinition(string Code, string Name, string Description, bool CustomAssignable, params ScopeType[] Scopes);

/// <summary>Display name and description of a SYSTEM role; the code is the stable identity.</summary>
public sealed record SystemRoleDefinition(string Code, string Name, string Description);

public static class IamAuthorizationCatalog
{
    public static readonly IReadOnlyList<SystemRoleDefinition> SystemRoleDefinitions = Array.AsReadOnly(new[]
    {
        new SystemRoleDefinition("SUPER_ADMIN", "Quản trị nền tảng",
            "Vận hành toàn bộ nền tảng BizConnect: duyệt và quản lý hiệp hội, gói dịch vụ và tài chính, danh mục hệ thống, cấu hình AI, tài khoản quản trị và nhật ký nền tảng. Vai trò hệ thống, không chỉnh sửa được."),
        new SystemRoleDefinition("ASSOCIATION_ADMIN", "Quản trị hiệp hội",
            "Quản trị một hiệp hội: hội viên và gói hội viên, tin tức, thông báo, sự kiện, biểu quyết, khảo sát, báo cáo và vai trò của nhân sự hiệp hội. Vai trò hệ thống, không chỉnh sửa được."),
        new SystemRoleDefinition("BUSINESS_OWNER", "Chủ doanh nghiệp",
            "Đại diện doanh nghiệp trên ứng dụng di động: hồ sơ doanh nghiệp, gia nhập và đóng phí hiệp hội, tham gia hoạt động cộng đồng và giao thương B2B. Vai trò hệ thống, không chỉnh sửa được."),
    });

    public static readonly IReadOnlyList<string> SystemRoles = Array.AsReadOnly(SystemRoleDefinitions.Select(r => r.Code).ToArray());

    /// <summary>
    /// The only permission of BUSINESS_OWNER. Effective access is read through role → permission rows, so the
    /// role needs one permission to be recognised in its Company; it grants nothing else.
    /// </summary>
    public const string CompanyAppAccess = "iam.company_app.access";
    /// <summary>Read-only access to the association's membership and event fee invoices (Billing checks it).</summary>
    public const string BillingInvoiceRead = "BILLING_INVOICE_READ";
    public static readonly IReadOnlyList<PermissionDefinition> Permissions = Array.AsReadOnly(new[]
    {
        new PermissionDefinition("iam.permissions.read", "Xem danh mục quyền", "Xem các quyền có thể gán cho vai trò.", true, ScopeType.PLATFORM, ScopeType.TENANT, ScopeType.COMPANY),
        new PermissionDefinition("iam.roles.read", "Xem vai trò nhân sự", "Xem các vai trò và quyền của từng vai trò.", true, ScopeType.PLATFORM, ScopeType.TENANT, ScopeType.COMPANY),
        new PermissionDefinition("iam.roles.manage", "Quản lý vai trò nhân sự", "Tạo, đổi tên và ngừng sử dụng vai trò.", true, ScopeType.TENANT),
        new PermissionDefinition("iam.role_permissions.manage", "Phân quyền cho vai trò", "Chọn các quyền mà một vai trò được làm.", true, ScopeType.TENANT),
        new PermissionDefinition("iam.role_assignments.read", "Xem nhân sự", "Xem danh sách và thông tin nhân sự.", true, ScopeType.PLATFORM, ScopeType.TENANT, ScopeType.COMPANY),
        new PermissionDefinition("iam.role_assignments.manage", "Quản lý nhân sự", "Thêm nhân sự, gửi lại mật khẩu tạm và thu hồi quyền.", true, ScopeType.TENANT),
        new PermissionDefinition(CompanyAppAccess, "Truy cập ứng dụng doanh nghiệp", "Đăng nhập và dùng ứng dụng di động cho doanh nghiệp mình đại diện.", false, ScopeType.COMPANY),
        new PermissionDefinition("iam.accounts.read", "Xem tài khoản người dùng", "Xem toàn bộ tài khoản trên nền tảng.", false, ScopeType.PLATFORM),
        new PermissionDefinition("iam.accounts.manage", "Quản lý tài khoản người dùng", "Khóa, mở khóa và vô hiệu hóa tài khoản trên nền tảng.", false, ScopeType.PLATFORM),
        new PermissionDefinition("iam.sessions.force_revoke", "Buộc đăng xuất", "Thu hồi phiên đăng nhập của tài khoản.", false, ScopeType.PLATFORM),
        new PermissionDefinition("TENANT_PROFILE_READ", "Xem hồ sơ hiệp hội", "Xem thông tin giới thiệu và liên hệ của hiệp hội.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_PROFILE_UPDATE", "Cập nhật hồ sơ hiệp hội", "Sửa thông tin giới thiệu, liên hệ và trang giới thiệu.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_BRANDING_READ", "Xem nhận diện thương hiệu", "Xem logo và màu thương hiệu.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_BRANDING_UPDATE", "Cập nhật nhận diện thương hiệu", "Đổi logo, biểu tượng và màu thương hiệu.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_FEATURE_READ", "Xem tính năng", "Xem các tính năng đang bật của hiệp hội.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_FEATURE_CONFIGURE", "Quản lý tính năng từng hiệp hội", "SA bật hoặc tắt tính năng trong phạm vi gói của từng hiệp hội.", false, ScopeType.PLATFORM),
        new PermissionDefinition("TENANT_QUOTA_READ", "Xem hạn mức", "Xem hạn mức của gói nền tảng.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_USAGE_READ", "Xem mức sử dụng", "Xem mức đã dùng so với hạn mức.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUBSCRIPTION_READ", "Xem gói nền tảng", "Xem gói đang dùng và thời hạn.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUBSCRIPTION_MANAGE", "Quản lý gói nền tảng", "Gia hạn, đổi gói và thanh toán gói nền tảng.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUPPORT_READ", "Xem yêu cầu hỗ trợ", "Xem các yêu cầu đã gửi tới BizConnect.", true, ScopeType.TENANT),
        new PermissionDefinition("TENANT_SUPPORT_CREATE", "Gửi yêu cầu hỗ trợ", "Gửi yêu cầu hỗ trợ tới BizConnect.", true, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_REPORT_READ", "Xem phân tích hội viên", "Xem phân tích hoạt động và mức độ gắn kết của hội viên.", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_AUDIT_READ", "Xem nhật ký kiểm toán", "Xem lịch sử thao tác trong hiệp hội.", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_FINANCIAL_READ", "Xem số liệu phí trong phân tích", "Xem hội phí và phí sự kiện của từng hội viên trong phân tích hội viên.", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition("INSIGHTS_EXPORT", "Xuất báo cáo", "Tải báo cáo về máy.", true, ScopeType.PLATFORM, ScopeType.TENANT),
        new PermissionDefinition(BillingInvoiceRead, "Xem hóa đơn thu phí", "Xem và xuất Excel hóa đơn hội phí, phí sự kiện của hiệp hội.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_CONTENT_READ", "Xem tin tức", "Xem tin tức và thông báo của hiệp hội.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_CONTENT_MANAGE", "Quản lý tin tức", "Đăng, sửa và gỡ tin tức, thông báo.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_SURVEY_READ", "Xem khảo sát", "Xem khảo sát và kết quả.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_SURVEY_MANAGE", "Quản lý khảo sát", "Tạo, mở và đóng khảo sát.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_SURVEY_RESPOND", "Trả lời khảo sát", "Gửi câu trả lời cho khảo sát.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_VOTING_READ", "Xem biểu quyết", "Xem biểu quyết và kết quả.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_VOTING_MANAGE", "Quản lý biểu quyết", "Tạo, mở và đóng biểu quyết.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_VOTING_CAST", "Bỏ phiếu biểu quyết", "Bỏ phiếu trong biểu quyết.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_READ", "Xem sự kiện", "Xem sự kiện của hiệp hội.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_MANAGE", "Quản lý sự kiện", "Tạo, sửa, công bố và hủy sự kiện.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_REGISTER", "Đăng ký sự kiện", "Đăng ký tham gia sự kiện.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_CHECKIN", "Check-in sự kiện", "Xác nhận người tham dự tại sự kiện.", true, ScopeType.TENANT),
        new PermissionDefinition("COMMUNITY_EVENT_ATTENDANCE_READ", "Xem danh sách tham dự", "Xem người đăng ký và người đã check-in.", true, ScopeType.TENANT),
    });
}
