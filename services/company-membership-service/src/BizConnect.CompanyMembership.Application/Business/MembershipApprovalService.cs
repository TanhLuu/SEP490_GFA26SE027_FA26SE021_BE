using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipApprovalService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing)
{
    public async Task<MembershipApprovalResult> ApproveAsync(Guid tenantId, Guid applicationId, MembershipApprovalInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var local = await store.TransactionAsync(async () =>
        {
            var app = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == applicationId && x.TenantId == tenantId, ct)
                ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
            Rules.Version(app.Version, input.Version);
            Rules.Require(MembershipRules.Transition(app.Status, MembershipApplicationStatus.APPROVED), 409, "INVALID_APPLICATION_TRANSITION");
            var company = await store.FindAsync<Company>(x => x.CompanyId == app.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            Rules.Require(input.ApprovedTierId != Guid.Empty, 400, "APPROVED_TIER_REQUIRED");
            var tier = await store.FindAsync<MembershipTier>(x => x.TierId == input.ApprovedTierId && x.TenantId == tenantId, ct)
                ?? throw new BusinessException(404, "TIER_NOT_FOUND");
            Rules.Require(MembershipRules.TierSelectable(tenantId, tier), 409, "TIER_NOT_ACTIVE");
            Rules.Require(app.RequestedTierId is null || app.RequestedTierId == tier.TierId, 409, "APPROVED_TIER_MISMATCH");
            var requirements = await store.ListAsync<MembershipApplicationRequirement>(x => x.ApplicationId == applicationId, ct);
            var documents = await store.ListAsync<MembershipApplicationDocument>(x => x.ApplicationId == applicationId, ct);
            MembershipRules.Complete(requirements, documents);
            Rules.Require(documents.All(x => !string.IsNullOrWhiteSpace(x.FileName) && !string.IsNullOrWhiteSpace(x.ObjectKey) &&
                x.ChecksumSha256.Length == 64 && x.ChecksumSha256.All(Uri.IsHexDigit)), 409, "INVALID_DOCUMENT_EVIDENCE");
            Rules.Require(await store.FindAsync<Membership>(x => x.TenantId == tenantId && x.CompanyId == app.CompanyId, ct) is null,
                409, "MEMBERSHIP_ALREADY_EXISTS");
            var now = clock.GetUtcNow();
            // Lookup failure aborts eligibility approval. An outage is never interpreted as free.
            var count = await billing.ApplicableRuleCountAsync(tenantId, tier.TierId, now, ct);
            Rules.Require(count is 0 or 1, 503, "BILLING_RULE_INVARIANT_FAILED");
            if (count == 1)
                Rules.Require(input.MembershipFeeDueAt is { Offset: var offset } due && offset == TimeSpan.Zero && due > now,
                    400, "MEMBERSHIP_FEE_DUE_AT_REQUIRED_UTC_FUTURE");
            app.Status = MembershipApplicationStatus.APPROVED; app.ApprovedTierId = tier.TierId;
            app.ReviewedByAccountId = actor.AccountId; app.ReviewedAt = now; app.DecisionReason = input.DecisionReason;
            app.UpdatedAt = now; store.Touch(app);
            // SourceId is always the linked application, including invitation-origin applications.
            var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = tenantId, CompanyId = app.CompanyId,
                TierId = tier.TierId, SourceType = MembershipSourceType.APPLICATION,
                SourceId = app.ApplicationId, Status = count == 0 ? MembershipStatus.ACTIVE : MembershipStatus.PENDING_FEE,
                StartsAt = count == 0 ? now : null, ActivatedAt = count == 0 ? now : null, CreatedAt = now, UpdatedAt = now };
            store.Add(member);
            store.Add(MembershipBillingRules.History(member, count == 0 ? "ACTIVATED" : "APPROVED_PENDING_FEE", null, actor.AccountId, now, input.DecisionReason));
            store.Add(MembershipBillingRules.Fact(member, "company.membership.created.v1", new { member.MembershipId, member.TenantId, member.CompanyId, status = member.Status.ToString() }, now));
            if (count == 0)
                store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1", new { member.MembershipId, member.TenantId, member.CompanyId }, now));
            else
                // Preserve the exact original obligation command for crash/timeout recovery in the
                // existing outbox. This is Company-owned intent, not an authoritative invoice copy.
                store.Add(MembershipBillingRules.Fact(member, MembershipBillingRules.FeeRequested,
                    new MembershipFeeInvoiceRequestV1(app.ApplicationId, tenantId, member.CompanyId, member.TierId, input.MembershipFeeDueAt!.Value), now));
            await store.SaveAsync(ct);
            return (App: app, Member: member);
        }, ct);
        if (local.Member.Status == MembershipStatus.ACTIVE) return new(local.App, local.Member, "NOT_REQUIRED");
        // Invoice HTTP is AFTER local commit; failure cannot erase a durable approval or activate it.
        try
        {
            var result = await ProvisionAsync(tenantId, local.Member.MembershipId, local.Member.Version, false, ct);
            return new(local.App, result.Membership, result.InvoiceProvisioningStatus);
        }
        catch (BusinessException error) when (error.Code.StartsWith("BILLING_", StringComparison.Ordinal))
        { return new(local.App, local.Member, error.Code); }
    }
    public async Task<MembershipInvoiceResult> RetryAsync(Guid tenantId, Guid membershipId, VersionCommand input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await ProvisionAsync(tenantId, membershipId, input.Version, true, ct);
    }
    public async Task<Membership> GetAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
    private async Task<MembershipInvoiceResult> ProvisionAsync(Guid tenantId, Guid id, long? version, bool recover, CancellationToken ct)
    {
        var member = await store.FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        Rules.Version(member.Version, version);
        Rules.Require(member.Status == MembershipStatus.PENDING_FEE && member.BillingInvoiceId is null, 409, "INVOICE_PROVISIONING_NOT_ALLOWED");
        var app = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == member.SourceId && x.TenantId == tenantId && x.CompanyId == member.CompanyId, ct);
        Rules.Require(app?.Status == MembershipApplicationStatus.APPROVED && app.ApprovedTierId == member.TierId, 409, "APPROVED_APPLICATION_REQUIRED");
        var command = await store.FindAsync<OutboxMessage>(x => x.AggregateId == id && x.EventType == MembershipBillingRules.FeeRequested, ct);
        Rules.Require(command is { PayloadVersion: 1 }, 409, "BILLING_ORIGINAL_REQUEST_MISSING");
        MembershipFeeInvoiceRequestV1 request;
        try { request = JsonSerializer.Deserialize<MembershipFeeInvoiceRequestV1>(command!.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!; }
        catch (JsonException) { throw new BusinessException(409, "BILLING_ORIGINAL_REQUEST_INVALID"); }
        Rules.Require(request is not null && request.MembershipFeeObligationId == app!.ApplicationId && request.TenantId == tenantId &&
            request.CompanyId == member.CompanyId && request.MembershipTierId == member.TierId && request.DueAt.Offset == TimeSpan.Zero,
            409, "BILLING_ORIGINAL_REQUEST_INVALID");
        var invoice = recover ? await billing.FindBySourceAsync(tenantId, request!.MembershipFeeObligationId, ct) : null;
        invoice ??= await billing.CreateAsync(request!, ct);
        MembershipBillingRules.Correlate(invoice, request!);
        return await store.SerializedAsync(id, async () =>
        {
            var current = await store.LockMembershipAsync(id, tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            if (current.BillingInvoiceId is { } existing)
            {
                Rules.Require(existing == invoice.InvoiceId, 409, "BILLING_CORRELATION_CONFLICT");
                return new MembershipInvoiceResult(current, "PROVISIONED");
            }
            Rules.Version(current.Version, version);
            Rules.Require(current.Status == MembershipStatus.PENDING_FEE, 409, "INVOICE_PROVISIONING_NOT_ALLOWED");
            current.BillingInvoiceId = invoice.InvoiceId; current.UpdatedAt = clock.GetUtcNow(); store.Touch(current);
            await store.SaveAsync(ct);
            return new MembershipInvoiceResult(current, "PROVISIONED");
        }, ct);
    }
}
