using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetTenantLanding;
public sealed record GetTenantLandingQuery(Guid TenantId) : IRequest<LandingSettingsView>;
