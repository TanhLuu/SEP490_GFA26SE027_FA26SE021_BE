using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipApprovalService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, MembershipQuotaGuard quota)
{
    public async Task<MembershipApprovalResult> ApproveAsync(Guid tenantId, Guid applicationId, MembershipApprovalInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var local = await store.SerializedAsync(tenantId, async () =>
        {
            var app = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == applicationId && x.TenantId == tenantId, ct)
                ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
            Rules.Version(app.Version, input.Version);
            Rules.Require(MembershipRules.Transition(app.Status, MembershipApplicationStatus.APPROVED), 409, "INVALID_APPLICATION_TRANSITION");
            var company = await store.FindAsync<Company>(x => x.CompanyId == app.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            await ApprovedBusinessProfile.RequireAsync(store, company.CompanyId, ct);
            Rules.Require(await store.FindAsync<Membership>(x => x.TenantId == tenantId && x.CompanyId == app.CompanyId, ct) is null,
                409, "MEMBERSHIP_ALREADY_EXISTS");
            var now = clock.GetUtcNow();
            await quota.EnsureAvailableAsync(tenantId, ct);
            app.Status = MembershipApplicationStatus.APPROVED;
            app.ReviewedByAccountId = actor.AccountId; app.ReviewedAt = now; app.DecisionReason = input.DecisionReason;
            app.UpdatedAt = now; store.Touch(app);
            // SourceId is always the linked application, including invitation-origin applications.
            var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = tenantId, CompanyId = app.CompanyId,
                PackageId = null, SourceType = MembershipSourceType.APPLICATION,
                SourceId = app.ApplicationId, Status = MembershipStatus.PENDING_FEE,
                StartsAt = null, ActivatedAt = null, CreatedAt = now, UpdatedAt = now };
            store.Add(member);
            store.Add(MembershipBillingRules.History(member, "APPROVED_PENDING_FEE", null, actor.AccountId, now, input.DecisionReason));
            store.Add(MembershipBillingRules.Fact(member, "company.membership.created.v1", new { member.MembershipId, member.TenantId, member.CompanyId, status = member.Status.ToString() }, now));
            await store.SaveAsync(ct);
            return (App: app, Member: member);
        }, ct);
        return new(local.App, local.Member, "AWAITING_PACKAGE_SELECTION");
    }
    public async Task<Membership> GetAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
}
