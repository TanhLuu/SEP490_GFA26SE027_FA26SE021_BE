using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadBrandingImage;

public sealed record UploadBrandingImageCommand(Guid TenantId, bool Favicon, byte[] Content,
    DateTimeOffset? ExpectedUpdatedAt) : ICommand<TenantBrandingResponse>;

public sealed class UploadBrandingImageCommandHandler(TenantBrandingImageService service)
    : IRequestHandler<UploadBrandingImageCommand, TenantBrandingResponse>
{
    public Task<TenantBrandingResponse> Handle(UploadBrandingImageCommand request, CancellationToken ct) =>
        service.UploadAsync(request.TenantId, request.Favicon, request.Content, request.ExpectedUpdatedAt, ct);
}
