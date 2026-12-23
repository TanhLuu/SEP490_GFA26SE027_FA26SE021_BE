using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantLifecycle;
/// <summary>What the platform should know before suspending, restoring, closing or reopening an association.</summary>
public sealed record GetTenantLifecycleQuery(Guid TenantId) : IQuery<TenantLifecycleView>;

/// <param name="SuspendedByDossier">The legal check raised the suspension, so an approved dossier lifts it.</param>
/// <param name="SetupCancelled">Closed before it ever operated; it can never be reopened.</param>
/// <param name="Blockers">What must be settled before closing.</param>
/// <param name="Warnings">What closing or suspending affects without blocking it.</param>
/// <param name="Unavailable">Services that could not answer; closing is refused until they do.</param>
public sealed record TenantLifecycleView(Guid TenantId, TenantStatus Status, long Version, bool SuspendedByDossier, DateTimeOffset? SuspendedAt, bool SetupCancelled,
    AssociationAdministratorState? Administrator, IReadOnlyList<TenantLifecycleItem> Blockers, IReadOnlyList<TenantLifecycleItem> Warnings,
    IReadOnlyList<UnappliedPayment> UnappliedPayments, IReadOnlyList<string> Unavailable);
