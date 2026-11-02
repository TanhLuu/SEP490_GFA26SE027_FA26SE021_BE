using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetEffectiveQuotas;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.TenantOperationsGetUsage;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsChangeSuspension;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsReactivate;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsStartClosing;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsClose;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.PlatformTenant.UnitTests;
public sealed partial class CatalogSubscriptionSupportTests
{
    // Test-only facade; all business behavior is exercised through production CQRS handlers.
    private sealed class TenantOperationsService
    {
        private readonly RecordingOperations store;
        private readonly ITenantAccessAuthorizer access;
        private readonly ICurrentAccount account;
        private readonly TimeProvider clock;
        private readonly IMediator mediator;
        public TenantOperationsService(RecordingOperations store, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock)
        {
            this.store = store;
            this.access = access;
            this.account = account;
            this.clock = clock;
            var services = new ServiceCollection();
            services.AddSingleton<ITenantOperationsReader>(store);
            services.AddMediatR(c => c.RegisterServicesFromAssembly(typeof(ITenantOperationsReader).Assembly));
            mediator = services.BuildServiceProvider().GetRequiredService<IMediator>();
        }

        public Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, CancellationToken ct) => new TenantOperationsGetEffectiveFeaturesQueryHandler(mediator, access, clock).Handle(new(tenantId), ct);
        public Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, CancellationToken ct) => new TenantOperationsGetEffectiveQuotasQueryHandler(mediator, access, clock).Handle(new(tenantId), ct);
        public Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quota, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) => new TenantOperationsGetUsageQueryHandler(store, access, clock, mediator).Handle(new(tenantId, quota, from, to), ct);
        public Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string code, UpdateTenantFeaturePreferenceRequest request, CancellationToken ct) => new BizConnect.PlatformTenant.Application.Features.TenantFeatureSettings.Commands.Set.SetCommandHandler(store, store, access, clock, mediator).Handle(new(tenantId, code, request), ct);
        public Task<TenantLifecycleResponse> ChangeSuspensionAsync(Guid tenantId, bool suspend, TenantSuspensionRequest request, CancellationToken ct)
        {
            store.PrepareSuspension(tenantId, suspend, request.Version ?? 1);
            return new TenantOperationsChangeSuspensionCommandHandler(store, store, account, clock).Handle(new(tenantId, suspend, request), ct);
        }

        public Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, CancellationToken ct) => new TenantOperationsReactivateCommandHandler(store, store, account, clock).Handle(new(tenantId), ct);
        public Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, CancellationToken ct) => new TenantOperationsStartClosingCommandHandler(store, store, account, clock).Handle(new(tenantId), ct);
        public Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, CancellationToken ct) => new TenantOperationsCloseCommandHandler(store, store, account, clock).Handle(new(tenantId), ct);
    }
}
