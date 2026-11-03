using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateTenantSupportRequest;
public sealed record CreateTenantSupportRequestCommand(Guid TenantId, CreateSupportRequest Request) : ICommand<SupportRequestResponse>;
