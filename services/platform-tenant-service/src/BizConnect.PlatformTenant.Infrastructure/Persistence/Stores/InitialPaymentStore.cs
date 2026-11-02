using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class InitialPaymentStore(PlatformTenantDbContext db) : IInitialPaymentStore
{
    public Task<AssociationRegistration?> RegistrationAsync(Guid id, Guid account, CancellationToken ct) => db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.AssociationRegistrationId == id && r.SubmittedByAccountId == account, ct);
    public Task<TenantSubscription?> InitialAsync(Guid tenant, Guid? subscription, CancellationToken ct)
    {
        var query = db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == tenant && s.Operation == SubscriptionOperation.INITIAL);
        return subscription is { } id ? query.SingleOrDefaultAsync(s => s.SubscriptionId == id, ct) : query.OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct);
    }

    public Task<TenantStatus> StatusAsync(Guid tenant, CancellationToken ct) => db.Tenants.AsNoTracking().Where(t => t.TenantId == tenant).Select(t => t.Status).SingleAsync(ct);
}
