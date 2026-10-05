using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MemberOfferService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    private async Task<Membership> Owner(Guid company, Guid membershipId, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == membershipId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
    private async Task<MemberOffer> Offer(Guid membershipId, Guid id, CancellationToken ct) =>
        await store.FindAsync<MemberOffer>(x => x.MembershipId == membershipId && x.MemberOfferId == id, ct) ?? throw new BusinessException(404, "OFFER_NOT_FOUND");
    private async Task<MembershipPage<MemberOfferView>> List(Membership member, int page, int size, CancellationToken ct)
    {
        var rows = await store.PageAsync<MemberOffer>(x => x.MembershipId == member.MembershipId, x => x.MemberOfferId, page, size, ct);
        return new(rows.Items.Select(x => new MemberOfferView(x, MembershipManagementRules.Visible(member.Status, x, clock.GetUtcNow()))).ToArray(), page, size, rows.Total);
    }
    public async Task<MembershipPage<MemberOfferView>> OwnerListAsync(Guid company, Guid id, int page, int size, CancellationToken ct) => await List(await Owner(company, id, ct), page, size, ct);
    public async Task<MemberOfferView> OwnerGetAsync(Guid company, Guid id, Guid offerId, CancellationToken ct)
    {
        var member = await Owner(company, id, ct); var offer = await Offer(id, offerId, ct);
        return new(offer, MembershipManagementRules.Visible(member.Status, offer, clock.GetUtcNow()));
    }
    public async Task<MembershipPage<MemberOfferView>> AssociationListAsync(Guid tenant, Guid id, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        return await List(member, page, size, ct);
    }
    public async Task<MemberOffer> WriteAsync(Guid company, Guid id, Guid? offerId, MemberOfferInput input, CancellationToken ct)
    {
        var existing = await Owner(company, id, ct);
        MembershipManagementRules.Period(input.ValidFrom, input.ValidTo);
        Rules.Require(!string.IsNullOrWhiteSpace(input.Title) && !string.IsNullOrWhiteSpace(input.Description), 400, "OFFER_FIELDS_REQUIRED");
        return await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, existing.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version); MembershipManagementRules.Active(member.Status);
            var now = clock.GetUtcNow();
            var offer = offerId is null ? new MemberOffer { MemberOfferId = Guid.NewGuid(), MembershipId = id, CreatedByAccountId = actor.AccountId, CreatedAt = now, Status = MemberOfferStatus.DRAFT } : await Offer(id, offerId.Value, ct);
            Rules.Require(offer.Status is MemberOfferStatus.DRAFT or MemberOfferStatus.ACTIVE, 409, "OFFER_NOT_EDITABLE");
            offer.Title = input.Title.Trim(); offer.Description = input.Description; offer.ValidFrom = input.ValidFrom; offer.ValidTo = input.ValidTo; offer.UpdatedAt = now;
            if (offerId is null) store.Add(offer); store.Touch(member); await store.SaveAsync(ct); return offer;
        }, ct);
    }
    public async Task<MemberOffer> StateAsync(Guid company, Guid id, Guid offerId, MemberOfferStatus target, VersionCommand input, CancellationToken ct)
    {
        var existing = await Owner(company, id, ct);
        return await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, existing.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version); var offer = await Offer(id, offerId, ct); var now = clock.GetUtcNow();
            if (target == MemberOfferStatus.ACTIVE)
            {
                MembershipManagementRules.Active(member.Status);
                Rules.Require(offer.Status is MemberOfferStatus.DRAFT or MemberOfferStatus.ACTIVE, 409, "INVALID_OFFER_TRANSITION");
                Rules.Require(offer.ValidTo is null || offer.ValidTo > now, 409, "OFFER_PERIOD_ENDED");
            }
            else if (target == MemberOfferStatus.EXPIRED) Rules.Require(offer.ValidTo is { } end && end <= now && offer.Status == MemberOfferStatus.ACTIVE, 409, "OFFER_PERIOD_NOT_ENDED");
            else Rules.Require(target == MemberOfferStatus.ARCHIVED, 400, "INVALID_OFFER_TRANSITION");
            offer.Status = target; offer.UpdatedAt = now; store.Touch(member); await store.SaveAsync(ct); return offer;
        }, ct);
    }
}
