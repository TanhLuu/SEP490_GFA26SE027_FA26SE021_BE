using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.SupportNotifications.Commands.DispatchSupportNotice;

/// <summary>Delivers at most one due support, legal-verification, tenant-status or renewal notice; false when none was handled.</summary>
public sealed record DispatchSupportNoticeCommand : IRequest<bool>;
