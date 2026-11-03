using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.AiEntitlementResync;
public sealed record AiEntitlementResyncCommand(Guid? TenantId) : IRequest<AiEntitlementResyncResponse>;
