using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Support;

public sealed class SupportService(
    ISupportRepository repository,
    ITenantAccessAuthorizer accessAuthorizer,
    ICurrentAccount currentAccount,
    TimeProvider timeProvider, ISupportConversationRepository conversation, SupportRoutingService routing) : ISupportService, ISupportAccessService
{
    public async Task<SupportRequestResponse> CreateAsync(Guid tenantId, CreateSupportRequest request, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.SupportCreate);
        request = await routing.ValidateTenantAsync(tenantId, request, cancellationToken);
        return await repository.CreateAsync(tenantId, GetAccountId(), request, timeProvider.GetUtcNow(), cancellationToken);
    }

    public async Task<SupportRequestResponse> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return await repository.GetTenantRequestAsync(tenantId, requestId, cancellationToken)
            ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
    }

    public Task<SupportRequestResponse> CancelAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken)
    {
        accessAuthorizer.EnsureTenantAccess(tenantId, TenantPermissions.SupportCancel);
        return conversation.CancelAsync(tenantId, requestId, GetAccountId(), "AA", timeProvider.GetUtcNow(), cancellationToken);
    }

    public async Task<SupportRequestResponse> GetByIdAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var item = await repository.GetByIdAsync(requestId, cancellationToken);
        return item is null || item.RecipientTenantId is not null ? throw new NotFoundException("Support request was not found.") : item;
    }

    public Task<SupportRequestResponse> StartAsync(Guid requestId, CancellationToken cancellationToken)
    {
        if (!currentAccount.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
        return conversation.StartAsync(requestId, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<SupportAccessGrantResponse> GrantAccessAsync(Guid requestId, CreateSupportAccessGrantRequest request, CancellationToken cancellationToken)
    {
        if (!SupportAccessScopes.IsSupported(request.ScopeCode))
        {
            throw new ApplicationValidationException("ScopeCode is not supported.");
        }

        return repository.GrantAccessAsync(requestId, request, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<SupportAccessGrantResponse> RevokeAccessAsync(Guid requestId, Guid grantId, CancellationToken cancellationToken) =>
        repository.RevokeAccessAsync(requestId, grantId, GetAccountId(), timeProvider.GetUtcNow(), cancellationToken);

    public Task<bool> IsSupportAccessGrantedAsync(Guid accountId, Guid tenantId, string scopeCode, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!SupportAccessScopes.IsSupported(scopeCode))
        {
            return Task.FromResult(false);
        }

        return repository.IsAccessGrantedAsync(accountId, tenantId, scopeCode, now, cancellationToken);
    }

    private Guid GetAccountId() => currentAccount.AccountId
        ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
}
