using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain;
public sealed record SetTenantSubdomainCommand(Guid TenantId, SetTenantSubdomainRequest Request) : IRequest<TenantSubdomainView>;
