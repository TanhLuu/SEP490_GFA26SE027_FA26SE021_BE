

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportMessage
{
    public Guid MessageId { get; set; }
    public Guid SupportRequestId { get; set; }
    public Guid? AuthorAccountId { get; set; }
    public BizConnect.PlatformTenant.Domain.Enums.SupportAuthorRole AuthorRole { get; set; } = BizConnect.PlatformTenant.Domain.Enums.SupportAuthorRole.SYSTEM;
    public BizConnect.PlatformTenant.Domain.Enums.SupportMessageKind Kind { get; set; } = BizConnect.PlatformTenant.Domain.Enums.SupportMessageKind.REPLY;
    public string Body { get; set; } = "";
    public Guid? ClientRequestId { get; set; }
    public string? InputHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
