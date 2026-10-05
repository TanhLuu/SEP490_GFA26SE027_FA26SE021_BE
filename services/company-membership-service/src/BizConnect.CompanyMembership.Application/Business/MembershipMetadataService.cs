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
    public async Task<MembershipPage<MembershipTag>> TagsAsync(Guid tenant, string? search, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await store.PageAsync<MembershipTag>(x => x.TenantId == tenant && (status == null || x.Status == status) && (search == null || x.Name.Contains(search)), x => x.MembershipTagId, page, size, ct);
    }
    public async Task<MembershipTag> TagAsync(Guid tenant, Guid id, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); return await TagCore(tenant, id, ct); }
    private async Task<MembershipTag> TagCore(Guid tenant, Guid id, CancellationToken ct) =>
        await store.FindAsync<MembershipTag>(x => x.TenantId == tenant && x.MembershipTagId == id, ct) ?? throw new BusinessException(404, "TAG_NOT_FOUND");
    public async Task<MembershipTag> WriteTagAsync(Guid tenant, Guid? id, MembershipTagInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); Rules.Require(!string.IsNullOrWhiteSpace(input.Name), 400, "TAG_NAME_REQUIRED");
        return await store.SerializedAsync(tenant, async () =>
        {
            var now = clock.GetUtcNow();
            var tag = id is null ? new MembershipTag { MembershipTagId = Guid.NewGuid(), TenantId = tenant, Status = ActiveStatus.ACTIVE, CreatedAt = now } : await TagCore(tenant, id.Value, ct);
            if (id is not null) Rules.Version(tag.Version, input.Version);
            tag.Name = input.Name.Trim(); tag.Description = input.Description; tag.UpdatedAt = now;
            if (id is null) store.Add(tag); else store.Touch(tag);
            await store.SaveAsync(ct); return tag;
        }, ct);
    }
    public async Task<MembershipTag> TagStateAsync(Guid tenant, Guid id, bool active, VersionCommand input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var tag = await TagCore(tenant, id, ct); Rules.Version(tag.Version, input.Version);
            tag.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE; tag.UpdatedAt = clock.GetUtcNow(); store.Touch(tag); await store.SaveAsync(ct); return tag;
        }, ct);
    }
    public async Task<IReadOnlyList<MembershipTag>> AssignmentsAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); await Member(tenant, id, ct);
        var tags = (await store.ListAsync<MembershipTagAssignment>(x => x.MembershipId == id, ct)).Select(x => x.MembershipTagId).ToArray();
        return await store.ListAsync<MembershipTag>(x => x.TenantId == tenant && tags.Contains(x.MembershipTagId), ct);
    }
    public async Task AssignAsync(Guid tenant, Guid id, Guid tagId, bool assign, VersionCommand input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        await store.SerializedAsync(tenant, async () =>
        {
            var member = await store.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version); var tag = await TagCore(tenant, tagId, ct);
            if (assign) Rules.Require(tag.Status == ActiveStatus.ACTIVE, 409, "TAG_NOT_ACTIVE");
            var row = await store.FindAsync<MembershipTagAssignment>(x => x.MembershipId == id && x.MembershipTagId == tagId, ct);
            if (assign && row is null) store.Add(new MembershipTagAssignment { MembershipId = id, MembershipTagId = tagId, AssignedByAccountId = actor.AccountId, AssignedAt = clock.GetUtcNow() });
            else if (!assign && row is not null) store.Remove(row);
            else return false; // Already in the desired assignment state; no duplicate/version/history write.
            store.Touch(member); await store.SaveAsync(ct); return true;
        }, ct);
    }
}
