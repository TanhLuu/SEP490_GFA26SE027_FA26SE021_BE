using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.AiAdmin;
public sealed record AiAdminCommand(AiAdminOperation Operation, string? Code, Guid? TenantId, object Body, string Correlation) : IRequest<object>;
