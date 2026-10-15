using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipMetadataService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    private async Task<Membership> Member(Guid tenant, Guid id, CancellationToken ct) =>
        await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    public async Task<IReadOnlyList<MembershipContact>> ContactsAsync(Guid tenant, Guid id, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); await Member(tenant, id, ct); return await store.ListAsync<MembershipContact>(x => x.MembershipId == id, ct); }
    public async Task<IReadOnlyList<MembershipContact>> OwnerContactsAsync(Guid company, Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        Rules.Require(await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == id, ct) is not null, 404, "MEMBERSHIP_NOT_FOUND");
        return await store.ListAsync<MembershipContact>(x => x.MembershipId == id, ct);
    }
    public async Task<MembershipContact> WriteContactAsync(Guid tenant, Guid id, Guid? contactId, MembershipContactInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(input.FullName) && input.AccountId != Guid.Empty, 400, "INVALID_MEMBERSHIP_CONTACT");
        return await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version);
            var contact = contactId is null ? new MembershipContact { MembershipContactId = Guid.NewGuid(), MembershipId = id, CreatedAt = clock.GetUtcNow() } :
                await store.FindAsync<MembershipContact>(x => x.MembershipId == id && x.MembershipContactId == contactId, ct) ?? throw new BusinessException(404, "CONTACT_NOT_FOUND");
            if (input.IsPrimary)
            {
                var old = await store.FindAsync<MembershipContact>(x => x.MembershipId == id && x.IsPrimary && x.MembershipContactId != contact.MembershipContactId, ct);
                if (old is not null) { old.IsPrimary = false; await store.SaveAsync(ct); }
                // Clear first within the same DB transaction so the existing partial unique index is never transiently violated.
            }
            contact.AccountId = input.AccountId; contact.FullName = input.FullName.Trim(); contact.PositionTitle = input.PositionTitle;
            contact.Email = input.Email; contact.Phone = input.Phone; contact.IsPrimary = input.IsPrimary;
            if (contactId is null) store.Add(contact);
            store.Touch(member); await store.SaveAsync(ct); return contact;
        }, ct);
    }
    public async Task DeleteContactAsync(Guid tenant, Guid id, Guid contactId, VersionCommand input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        await store.SerializedAsync(id, async () =>
        {
            var member = await store.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version);
            var contact = await store.FindAsync<MembershipContact>(x => x.MembershipId == id && x.MembershipContactId == contactId, ct) ?? throw new BusinessException(404, "CONTACT_NOT_FOUND");
            store.Remove(contact); store.Touch(member); await store.SaveAsync(ct); return true;
        }, ct);
    }
}
