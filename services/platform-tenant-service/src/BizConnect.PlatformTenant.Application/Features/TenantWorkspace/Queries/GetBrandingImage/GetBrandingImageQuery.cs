using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetBrandingImage;

public sealed record GetBrandingImageQuery(Guid TenantId, bool Favicon) : IQuery<TenantBrandingImage>;
public sealed record GetPublicBrandingImageQuery(string Subdomain, bool Favicon) : IQuery<TenantBrandingImage>;

public sealed class GetBrandingImageQueryHandler(TenantBrandingImageService service)
    : IRequestHandler<GetBrandingImageQuery, TenantBrandingImage>, IRequestHandler<GetPublicBrandingImageQuery, TenantBrandingImage>
{
    public Task<TenantBrandingImage> Handle(GetBrandingImageQuery request, CancellationToken ct) =>
        service.ReadAsync(request.TenantId, request.Favicon, ct);
    public Task<TenantBrandingImage> Handle(GetPublicBrandingImageQuery request, CancellationToken ct) =>
        service.ReadPublicAsync(request.Subdomain, request.Favicon, ct);
}
