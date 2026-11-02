using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.AiAdmin;
public sealed record AiAdminQuery(AiAdminOperation Operation, Guid? TenantId, string Correlation, string? Code = null) : IRequest<object>;
