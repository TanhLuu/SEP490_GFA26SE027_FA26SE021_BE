using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.CreateSupportTicket;
public sealed record CreateSupportTicketCommand(Guid OwnerId, Guid Actor, CreateSupportRequest Request, DateTimeOffset Now, bool Company) : IRequest<SupportRequestResponse>;
