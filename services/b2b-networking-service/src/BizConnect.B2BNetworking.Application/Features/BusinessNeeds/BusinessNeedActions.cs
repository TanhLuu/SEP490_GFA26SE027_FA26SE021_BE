using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

/// <summary>Steps the business post use cases share: the guarded state change of an existing post and its lifecycle event.</summary>
public sealed class BusinessNeedActions(ICurrentActor actor, IBusinessNeedStore repository,
    IBusinessNeedUnitOfWork unitOfWork, IOutboxStore outbox, IClock clock,
    Features.MembershipBenefits.MemberBenefitGate? benefits = null)
{
    public Task<BusinessNeedView> ChangeAsync(Guid companyId, Guid needId, long expectedVersion,
        string action, BusinessNeedDetails? details, IReadOnlyCollection<Guid>? scopes, CancellationToken ct, DateTimeOffset? expiresAt = null, bool changeExpiry = false)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, companyId);
        return BusinessNeedExecution.RunAsync(async () =>
        {
            var before = await repository.GetForMutationAsync(companyId, needId, ct)
                ?? throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
            before.CheckVersion(expectedVersion);
            var oldScopes = before.Status == BusinessNeedStatus.ACTIVE ? before.Scopes.Select(x => x.TenantId).ToArray() : [];
            var desired = action == "Updated" ? BusinessNeedPolicy.Validate(details!, scopes!)
                : before.Scopes.Select(x => x.TenantId).ToArray();
            var nextActive = action == "Activated" || before.Status == BusinessNeedStatus.ACTIVE && action is "Updated" or "DisplayExpiryChanged";
            if (nextActive && desired.Length == 0) throw new RequestFailure(400, "MEMBERSHIP_BENEFIT_TENANT_REQUIRED");
            var added = nextActive ? desired.Except(oldScopes).ToArray() : [];
            var removed = oldScopes.Except(nextActive ? desired : []).ToArray();
            var gate = added.Length != 0 || removed.Length != 0
                ? benefits ?? throw new RequestFailure(503, "MEMBERSHIP_BENEFIT_UNAVAILABLE") : benefits;
            foreach (var tenant in added)
            {
                await BusinessNeedAuthorization.RequireScopesAsync(repository, companyId, [tenant], ct);
                var references = await repository.ActiveReferencesAsync(companyId, tenant, ct);
                await gate!.RegisterExistingAsync(tenant, companyId, "B2B_ACTIVE_BUSINESS_NEED",
                    references.Select(x => x.ToString("N")).ToArray(), ct);
            }
            var reservations = added.Select(tenant => Features.MembershipBenefits.MemberBenefitGate.Reservation(tenant, companyId,
                "B2B_ACTIVE_BUSINESS_NEED", $"need:{needId:N}:{expectedVersion}:{tenant:N}", needId.ToString("N"))).ToArray();
            async Task<BusinessNeedView> WriteAsync() {
            var saved = await unitOfWork.ExecuteAsync(async token =>
        {
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, companyId, token);
            if (details is not null) await repository.ValidateTradeReferencesAsync(details.Trade, before.Trade(), token);
            var need = await repository.GetForMutationAsync(companyId, needId, token)
                ?? throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
            need.CheckVersion(expectedVersion);
            if (action == "Updated")
            {
                var category = await repository.SelectableCategoryAsync(details!.ProductCategoryId, token);
                var normalized = BusinessNeedPolicy.Validate(details!, scopes!);
                await BusinessNeedAuthorization.RequireScopesAsync(repository, companyId, normalized, token);
                need.Update(details!, normalized, expectedVersion, clock.UtcNow, expiresAt, changeExpiry);
                need.ProductCategory = category;
            }
            else if (action == "Activated")
            {
                var category = await repository.SelectableCategoryAsync(need.ProductCategoryId, token);
                var normalized = BusinessNeedPolicy.Validate(need.Details(), need.Scopes.Select(x => x.TenantId).ToArray());
                await BusinessNeedAuthorization.RequireScopesAsync(repository, companyId, normalized, token);
                need.Activate(expectedVersion, clock.UtcNow);
                need.ProductCategory = category;
            }
            else if (action == "DisplayExpiryChanged") { await BusinessNeedAuthorization.RequireScopesAsync(repository, companyId, need.Scopes.Select(x => x.TenantId).ToArray(), token); need.ChangeExpiry(expectedVersion, expiresAt, clock.UtcNow); }
            else if (action == "Paused") need.Pause(expectedVersion, clock.UtcNow);
            else if (action == "Closed") need.Close(expectedVersion, clock.UtcNow);
            else throw new RequestFailure(400, "INVALID_NEED_ACTION");
            await AppendEventAsync(need, action, token);
            return need;
        }, ct);
            return BusinessNeedView.From(saved, clock.UtcNow);
            }
            var result = reservations.Length == 0 ? await WriteAsync() : await gate!.ExecuteAsync(reservations, WriteAsync, ct);
            foreach (var tenant in removed)
                await gate!.ReleaseEventuallyAsync(Features.MembershipBenefits.MemberBenefitGate.Reservation(tenant, companyId,
                    "B2B_ACTIVE_BUSINESS_NEED", $"need-release:{needId:N}:{expectedVersion}:{tenant:N}", needId.ToString("N")), CancellationToken.None);
            return result;
        });
    }

    public Task AppendEventAsync(BusinessNeed need, string action, CancellationToken ct) =>
        outbox.AddAsync(new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "BizConnect.B2BNetworking.BusinessNeed" + action + ".v1",
            AggregateType = "BusinessNeed",
            AggregateId = need.BusinessNeedId,
            PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(new BusinessNeedChangedV1(need.BusinessNeedId, need.CompanyId,
                need.Version, need.Status.ToString(), need.UpdatedAt)),
            OccurredAt = need.UpdatedAt
        }, ct);
}
