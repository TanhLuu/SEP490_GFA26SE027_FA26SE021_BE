using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SaveTenantLanding;
public sealed record SaveTenantLandingCommand(Guid TenantId, UpdateLandingSettingsRequest Request) : IRequest<LandingSettingsView>;
