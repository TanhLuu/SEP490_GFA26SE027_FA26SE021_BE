using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.Create;
public sealed record CreateCommand(Guid TenantId, CreateSupportRequest Request) : ICommand<SupportRequestResponse>;
