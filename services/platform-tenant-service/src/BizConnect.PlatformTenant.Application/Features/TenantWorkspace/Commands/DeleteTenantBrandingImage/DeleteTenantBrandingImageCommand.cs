using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteTenantBrandingImage;
public sealed record DeleteTenantBrandingImageCommand(Guid TenantId, bool Favicon, DateTimeOffset? ExpectedUpdatedAt) : ICommand<TenantBrandingResponse>;
