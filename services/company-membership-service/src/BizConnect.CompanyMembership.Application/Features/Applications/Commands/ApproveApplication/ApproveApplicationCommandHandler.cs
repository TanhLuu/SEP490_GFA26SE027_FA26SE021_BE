using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;
public sealed class ApproveApplicationCommandHandler(MembershipQuotaGuardActions membershipQuotaGuardActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IMembershipStore memberships) : IRequestHandler<ApproveApplicationCommand, MembershipApprovalResult>
{
    public async Task<MembershipApprovalResult> Handle(ApproveApplicationCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var applicationId = request.ApplicationId;
        var input = request.Input;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        var local = await store.SerializedAsync(tenantId, async () =>
        {
            var app = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == applicationId && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
            Rules.Version(app.Version, input.Version);
            Rules.Require(MembershipApplicationRules.Transition(app.Status, MembershipApplicationStatus.APPROVED), 409, "INVALID_APPLICATION_TRANSITION");
            var company = await store.FindAsync<Company>(x => x.CompanyId == app.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            await ApprovedBusinessProfile.RequireAsync(store, company.CompanyId, ct);
            var previous = await store.FindAsync<Membership>(x => x.TenantId == tenantId && x.CompanyId == app.CompanyId, ct);
            Rules.Require(previous is null || previous.Status == MembershipStatus.CANCELLED, 409, "MEMBERSHIP_ALREADY_EXISTS");
            var now = clock.GetUtcNow();
            await membershipQuotaGuardActions.QuotaEnsureAvailableAsync(tenantId, ct);
            app.Status = MembershipApplicationStatus.APPROVED;
            app.ReviewedByAccountId = actor.AccountId;
            app.ReviewedAt = now;
            app.DecisionReason = null;
            app.UpdatedAt = now;
            store.Touch(app);
            // SourceId is always the linked application, including invitation-origin applications.
            var member = new Membership
            {
                MembershipId = Guid.NewGuid(),
                TenantId = tenantId,
                CompanyId = app.CompanyId,
                PackageId = null,
                SourceType = MembershipSourceType.APPLICATION,
                SourceId = app.ApplicationId,
                Status = MembershipStatus.PENDING_FEE,
                StartsAt = null,
                ActivatedAt = null,
                CreatedAt = now,
                UpdatedAt = now
            };
            if (previous is null)
                store.Add(member);
            else
            {
                member = await memberships.LockMembershipAsync(previous.MembershipId, tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
                member.Status = MembershipStatus.PENDING_FEE;
                member.PackageId = null;
                member.BillingInvoiceId = null;
                member.StartsAt = null;
                member.EndsAt = null;
                member.ActivatedAt = null;
                member.SourceType = MembershipSourceType.APPLICATION;
                member.SourceId = app.ApplicationId;
                member.UpdatedAt = now;
                store.Touch(member);
            }

            store.Add(MembershipBillingRules.History(member, previous is null ? "APPROVED_PENDING_FEE" : "REJOINED_PENDING_FEE", previous is null ? null : MembershipStatus.CANCELLED, actor.AccountId, now, null));
            store.Add(MembershipBillingRules.Fact(member, "company.membership.created.v1", new { member.MembershipId, member.TenantId, member.CompanyId, status = member.Status.ToString() }, now));
            await store.SaveAsync(ct);
            return (App: app, Member: member);
        }, ct);
        return new(local.App, local.Member, "AWAITING_PACKAGE_SELECTION");
    }
}
