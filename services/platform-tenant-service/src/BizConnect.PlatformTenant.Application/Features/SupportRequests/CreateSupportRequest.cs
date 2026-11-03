
namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record CreateSupportRequest(string Subject, string Description, Guid? RecipientTenantId = null)
{
    // Populated only by the multipart endpoint; JSON callers cannot supply embedded file data.
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<SupportAttachmentFile> Files { get; init; } = [];
}
