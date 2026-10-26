using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Support;

public sealed class SupportRoutingService(ICurrentAccount account, ITenantAccessAuthorizer access,
    ICompanySupportRelations relations, IAssociationSupportInbox inbox, ISupportTargetReader targets)
{
    private Guid Owner(Guid companyId)
    {
        if (account.IsSuperAdmin || account.CompanyId != companyId || companyId == Guid.Empty ||
            !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase) || account.AccountId is null)
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId.Value;
    }

    private void Tenant(Guid tenantId)
    {
        if (account.IsSuperAdmin) throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportCreate);
    }

    public IReadOnlyList<SupportCategoryOption> TenantOptions(Guid tenantId) { Tenant(tenantId); return SupportIssueCatalog.Options(false); }
    public IReadOnlyList<SupportCategoryOption> CompanyOptions(Guid companyId) { Owner(companyId); return SupportIssueCatalog.Options(true); }

    private async Task<SupportTargetScope> CompanyScope(Guid companyId, string code, Guid? recipient, CancellationToken ct)
    {
        Owner(companyId);
        var category = SupportRouting.Parse(code);
        SupportRouting.EnsureAllowed(category, SupportRouting.Channel(companyId, recipient));
        if (recipient is { } tenant && !(await inbox.RecipientsAsync(await relations.TenantIdsAsync(companyId, ct), ct)).Any(x => x.TenantId == tenant))
            throw new ForbiddenException("The company has no support relationship with this association.");
        return new(category, null, companyId, recipient);
    }

    private SupportTargetScope TenantScope(Guid tenantId, string code)
    {
        Tenant(tenantId);
        var category = SupportRouting.Parse(code);
        SupportRouting.EnsureAllowed(category, SupportChannel.AA_TO_SA);
        return new(category, tenantId, null, null);
    }

    public Task<SupportTargetPage> TenantTargetsAsync(Guid tenantId, string category, int page, CancellationToken ct) =>
        ListAsync(TenantScope(tenantId, category), page, ct);

    public async Task<SupportTargetPage> CompanyTargetsAsync(Guid companyId, string category, Guid? recipient, int page, CancellationToken ct) =>
        await ListAsync(await CompanyScope(companyId, category, recipient, ct), page, ct);

    private Task<SupportTargetPage> ListAsync(SupportTargetScope scope, int page, CancellationToken ct)
    {
        if (page is < 1 or > 10000) throw new ApplicationValidationException("Invalid related object page.");
        var auto = AutomaticTarget(scope);
        if (auto is { } id) return Task.FromResult(new SupportTargetPage([new(id, "Hồ sơ của người gửi")], 1, false));
        return targets.ListAsync(scope, page, ct);
    }

    private Guid? AutomaticTarget(SupportTargetScope scope) => SupportRouting.ObjectType(scope.Category) switch
    {
        SupportObjectType.ACCOUNT => account.AccountId,
        SupportObjectType.TENANT => scope.TenantId,
        SupportObjectType.COMPANY => scope.CompanyId,
        _ => null
    };

    public async Task<CreateSupportRequest> ValidateTenantAsync(Guid tenantId, CreateSupportRequest request, CancellationToken ct)
    {
        if (request.RecipientTenantId is not null) throw new ApplicationValidationException("Association requests are sent to BizConnect.");
        return await ValidateAsync(TenantScope(tenantId, request.Category), request, ct);
    }

    public async Task<CreateSupportRequest> ValidateCompanyAsync(Guid companyId, CreateSupportRequest request, CancellationToken ct) =>
        await ValidateAsync(await CompanyScope(companyId, request.Category, request.RecipientTenantId, ct), request, ct);

    private async Task<CreateSupportRequest> ValidateAsync(SupportTargetScope scope, CreateSupportRequest request, CancellationToken ct)
    {
        var automatic = AutomaticTarget(scope);
        if (automatic is { } own)
        {
            if (request.RelatedObjectId is { } supplied && supplied != own) throw new ForbiddenException("The related profile must belong to the sender.");
            return request with { RelatedObjectId = own };
        }
        if (request.RelatedObjectId is { } id)
        {
            if (id == Guid.Empty || SupportRouting.ObjectType(scope.Category) == SupportObjectType.NONE)
                throw new ApplicationValidationException("This category does not accept that related object.");
            await targets.EnsureAsync(scope, id, false, ct);
        }
        return request;
    }

    /// <summary>Called only after the role-specific request lookup; does not create any access grant.</summary>
    public async Task<SupportHandlerContext> HandlerContextAsync(SupportRequestResponse request, CancellationToken ct)
    {
        var channel = request.Channel;
        if (channel == SupportChannel.BUSINESS_TO_AA)
        {
            if (account.IsSuperAdmin) throw new ForbiddenException("This request belongs to the association.");
            access.EnsureTenantAccess(request.RecipientTenantId!.Value, TenantPermissions.SupportRead);
        }
        else if (!account.IsSuperAdmin) throw new ForbiddenException("Platform support is required.");
        var category = SupportRouting.Parse(request.Category);
        // Legacy requests may predate responsibility rules; do not expose links across those boundaries.
        var actions = new List<SupportOpenAction>();
        if (SupportRouting.Allows(category, channel) && request.RelatedObjectId is { } id)
        {
            var kind = SupportRouting.ObjectType(category);
            if (kind is SupportObjectType.INVOICE or SupportObjectType.MEMBERSHIP or SupportObjectType.MEMBERSHIP_APPLICATION or SupportObjectType.EVENT or SupportObjectType.SUBSCRIPTION)
                await targets.EnsureAsync(new(category, request.TenantId, request.RequesterCompanyId, request.RecipientTenantId), id, true, ct);
            var code = kind switch
            {
                SupportObjectType.ACCOUNT => "ADMIN_ACCOUNT",
                SupportObjectType.TENANT => "ADMIN_TENANT",
                SupportObjectType.COMPANY when category == SupportCategory.COMPANY_REGISTRATION => "ADMIN_COMPANY_REGISTRATION",
                SupportObjectType.COMPANY => "ADMIN_COMPANY",
                SupportObjectType.SUBSCRIPTION => "ADMIN_SUBSCRIPTION",
                SupportObjectType.INVOICE => channel == SupportChannel.BUSINESS_TO_AA ? "ASSOCIATION_INVOICE" : "ADMIN_INVOICE",
                SupportObjectType.MEMBERSHIP_APPLICATION when channel == SupportChannel.BUSINESS_TO_AA => "ASSOCIATION_APPLICATION",
                SupportObjectType.MEMBERSHIP when channel == SupportChannel.BUSINESS_TO_AA => "ASSOCIATION_MEMBERSHIP",
                SupportObjectType.EVENT when channel == SupportChannel.BUSINESS_TO_AA => "ASSOCIATION_EVENT",
                _ => null
            };
            if (code is not null) actions.Add(new(code, kind switch
            {
                SupportObjectType.ACCOUNT => "Mở tài khoản", SupportObjectType.TENANT => "Mở hiệp hội",
                SupportObjectType.COMPANY => category == SupportCategory.COMPANY_REGISTRATION ? "Mở hồ sơ đăng ký doanh nghiệp" : "Mở doanh nghiệp", SupportObjectType.SUBSCRIPTION => "Mở gói dịch vụ",
                SupportObjectType.INVOICE => "Mở hóa đơn", SupportObjectType.MEMBERSHIP_APPLICATION => "Mở đơn gia nhập",
                SupportObjectType.MEMBERSHIP => "Mở hồ sơ hội viên", _ => "Mở sự kiện"
            }, id, request.TenantId ?? request.RecipientTenantId));
        }
        return new(channel, request.CategoryLabel, request.RelatedObjectId, request.SourceScreen, request.OccurredAt, actions);
    }
}
