using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadTenantBrandingImage;
public sealed record UploadTenantBrandingImageCommand(Guid TenantId, bool Favicon, byte[] Content, DateTimeOffset? ExpectedUpdatedAt) : ICommand<TenantBrandingResponse>;
