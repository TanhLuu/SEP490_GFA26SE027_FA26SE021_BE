using BizConnect.PlatformTenant.Domain.Entities;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSites.Commands.SetTenantSubdomain;
public sealed class SetTenantSubdomainCommandHandler(ITenantSiteStore store, ITenantSiteSettings settings, TimeProvider clock, ITenantSiteWriteStore writes) : IRequestHandler<SetTenantSubdomainCommand, TenantSubdomainView>
{
    public async Task<TenantSubdomainView> Handle(SetTenantSubdomainCommand request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var subdomain = TenantSiteRules.Normalize(request.Request.Subdomain, settings.ReservedSubdomains);
        var expectedVersion = request.Request.ExpectedVersion;
        var now = clock.GetUtcNow();
        var tenant = await writes!.TenantAsync(tenantId, ct) ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        if (tenant.Version != expectedVersion)
            throw new ConflictException("Hiệp hội vừa được cập nhật. Hãy tải lại rồi thử lại.");
        if (!tenant.CanManageSubdomain())
            throw new ConflictException("Chỉ được tạo hoặc thay đổi subdomain sau khi hiệp hội hoàn tất khởi tạo và đang hoạt động.");
        if (subdomain is not null && await store.IsTakenAsync(subdomain, tenantId, ct))
            throw new ConflictException("Subdomain đã được hiệp hội khác sử dụng.");
        tenant.ChangeSubdomain(subdomain, now);
        await writes.SaveSubdomainAsync(ct);
        return new(tenant.TenantId, tenant.TenantCode, tenant.Subdomain, tenant.Version, CanManageSubdomain: tenant.CanManageSubdomain());
    }
}
