using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequest;
public sealed record GetAdminSupportRequestQuery(Guid RequestId) : IQuery<SupportRequestResponse>;
