using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CleanupSupportAttachments;
public sealed record CleanupSupportAttachmentsCommand(DateTimeOffset Now) : IRequest<int>;
