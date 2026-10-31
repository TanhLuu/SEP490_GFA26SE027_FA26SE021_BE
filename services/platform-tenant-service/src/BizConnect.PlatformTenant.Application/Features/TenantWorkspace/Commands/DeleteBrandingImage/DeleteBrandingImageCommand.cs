using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.DeleteBrandingImage;

public sealed record DeleteBrandingImageCommand(Guid TenantId, bool Favicon,
    DateTimeOffset? ExpectedUpdatedAt) : ICommand<TenantBrandingResponse>;

public sealed class DeleteBrandingImageCommandHandler(TenantBrandingImageService service)
    : IRequestHandler<DeleteBrandingImageCommand, TenantBrandingResponse>
{
    public Task<TenantBrandingResponse> Handle(DeleteBrandingImageCommand request, CancellationToken ct) =>
        service.DeleteAsync(request.TenantId, request.Favicon, request.ExpectedUpdatedAt, ct);
}
