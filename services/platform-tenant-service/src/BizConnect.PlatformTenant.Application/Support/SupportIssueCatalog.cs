using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Support;

public sealed record SupportCategoryOption(SupportCategory Code, string Label, SupportChannel Channel, SupportObjectType ObjectType);
public sealed record SupportTargetOption(Guid Id, string Label);
public sealed record SupportTargetPage(IReadOnlyList<SupportTargetOption> Items, int Page, bool HasMore);
public sealed record SupportOpenAction(string Code, string Label, Guid ObjectId, Guid? TenantId = null);
public sealed record SupportHandlerContext(SupportChannel Channel, string CategoryLabel, Guid? RelatedObjectId,
    string? SourceScreen, DateTimeOffset? OccurredAt, IReadOnlyList<SupportOpenAction> Actions);
public sealed record SupportTargetScope(SupportCategory Category, Guid? TenantId, Guid? CompanyId, Guid? RecipientTenantId);

public interface ISupportTargetReader
{
    Task<SupportTargetPage> ListAsync(SupportTargetScope scope, int page, CancellationToken ct);
    Task EnsureAsync(SupportTargetScope scope, Guid objectId, bool receiver, CancellationToken ct);
}

public static class SupportIssueCatalog
{
    public static string Label(string category) => Enum.TryParse<SupportCategory>(category, out var value) && Enum.IsDefined(value)
        ? Label(value) : category;

    public static string Label(SupportCategory category) => category switch
    {
        SupportCategory.ACCOUNT_ACCESS => "Tài khoản và đăng nhập",
        SupportCategory.ASSOCIATION_PROFILE => "Hồ sơ hiệp hội trên BizConnect",
        SupportCategory.PLATFORM_SUBSCRIPTION => "Gói dịch vụ BizConnect",
        SupportCategory.PLATFORM_SUBSCRIPTION_PAYMENT => "Thanh toán gói dịch vụ BizConnect",
        SupportCategory.COMPANY_PROFILE => "Hồ sơ doanh nghiệp trên BizConnect",
        SupportCategory.COMPANY_REGISTRATION => "Đăng ký doanh nghiệp trên BizConnect",
        SupportCategory.MEMBERSHIP_APPLICATION => "Đơn gia nhập hiệp hội",
        SupportCategory.MEMBERSHIP_RENEWAL => "Trạng thái và gia hạn hội viên",
        SupportCategory.MEMBERSHIP_FEE_PAYMENT => "Thanh toán hội phí",
        SupportCategory.MEMBERSHIP_BENEFIT => "Quyền lợi và truy cập của hội viên",
        SupportCategory.ASSOCIATION_EVENT => "Sự kiện của hiệp hội",
        SupportCategory.EVENT_FEE_PAYMENT => "Thanh toán phí sự kiện",
        SupportCategory.PLATFORM_TECHNICAL => "Lỗi chức năng nền tảng BizConnect",
        SupportCategory.ASSOCIATION_TECHNICAL => "Chức năng do hiệp hội quản lý",
        SupportCategory.PLATFORM_OTHER => "Vấn đề khác thuộc BizConnect",
        SupportCategory.ASSOCIATION_OTHER => "Vấn đề khác thuộc hiệp hội",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    public static IReadOnlyList<SupportCategoryOption> Options(bool company) => Enum.GetValues<SupportCategory>()
        .SelectMany(category => Enum.GetValues<SupportChannel>()
            .Where(channel => (company ? channel != SupportChannel.AA_TO_SA : channel == SupportChannel.AA_TO_SA) && SupportRouting.Allows(category, channel))
            .Select(channel => new SupportCategoryOption(category, Label(category), channel, SupportRouting.ObjectType(category))))
        .ToArray();
}
