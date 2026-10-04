using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record UnitParticipation(OrganizationUnitMembership Participation, bool EffectivelyActive);
public sealed class OrganizationUnitService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    private async Task<OrganizationUnitType> Type(Guid tenant, Guid id, CancellationToken ct) =>
        await store.FindAsync<OrganizationUnitType>(x => x.TenantId == tenant && x.UnitTypeId == id, ct) ?? throw new BusinessException(404, "UNIT_TYPE_NOT_FOUND");
    private async Task<OrganizationUnit> Unit(Guid tenant, Guid id, CancellationToken ct) =>
        await store.FindAsync<OrganizationUnit>(x => x.TenantId == tenant && x.OrganizationUnitId == id, ct) ?? throw new BusinessException(404, "UNIT_NOT_FOUND");
    public async Task<MembershipPage<OrganizationUnitType>> TypesAsync(Guid tenant, int page, int size, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); return await store.PageAsync<OrganizationUnitType>(x => x.TenantId == tenant, x => x.UnitTypeId, page, size, ct); }
    public async Task<OrganizationUnitType> GetTypeAsync(Guid tenant, Guid id, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); return await Type(tenant, id, ct); }
    public async Task<OrganizationUnitType> WriteTypeAsync(Guid tenant, Guid? id, UnitTypeInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(input.Code) && !string.IsNullOrWhiteSpace(input.Name), 400, "UNIT_TYPE_FIELDS_REQUIRED");
        return await store.SerializedAsync(tenant, async () =>
        {
            var row = id is null ? new OrganizationUnitType { UnitTypeId = Guid.NewGuid(), TenantId = tenant, Status = ActiveStatus.ACTIVE } : await Type(tenant, id.Value, ct);
            row.Code = input.Code.Trim().ToUpperInvariant(); row.Name = input.Name.Trim(); row.Description = input.Description;
            if (id is null) store.Add(row); await store.SaveAsync(ct); return row;
        }, ct);
    }
    public async Task<OrganizationUnitType> TypeStateAsync(Guid tenant, Guid id, bool active, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var row = await Type(tenant, id, ct);
            if (!active) Rules.Require((await store.ListAsync<OrganizationUnit>(x => x.TenantId == tenant && x.UnitTypeId == id && x.Status == OrganizationUnitStatus.ACTIVE, ct)).Count == 0,
                409, "UNIT_TYPE_IN_ACTIVE_USE");
            row.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE; await store.SaveAsync(ct); return row;
        }, ct);
    }
    public async Task<MembershipPage<OrganizationUnit>> UnitsAsync(Guid tenant, int page, int size, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); return await store.PageAsync<OrganizationUnit>(x => x.TenantId == tenant, x => x.OrganizationUnitId, page, size, ct); }
    public async Task<OrganizationUnit> GetUnitAsync(Guid tenant, Guid id, CancellationToken ct)
    { await actor.AssociationAsync(tenant, ct); return await Unit(tenant, id, ct); }
    private async Task ValidateUnit(OrganizationUnit unit, CancellationToken ct)
    {
        Rules.Require((await Type(unit.TenantId, unit.UnitTypeId, ct)).Status == ActiveStatus.ACTIVE, 409, "UNIT_TYPE_NOT_ACTIVE");
        var rows = await store.ListAsync<OrganizationUnit>(x => x.TenantId == unit.TenantId, ct);
        MembershipManagementRules.Hierarchy(unit.OrganizationUnitId, unit.ParentUnitId, rows.ToDictionary(x => x.OrganizationUnitId, x => x.ParentUnitId));
        var parent = unit.ParentUnitId;
        while (parent is { } next)
        {
            var ancestor = rows.Single(x => x.OrganizationUnitId == next);
            Rules.Require(ancestor.Status == OrganizationUnitStatus.ACTIVE, 409, "PARENT_UNIT_NOT_ACTIVE"); parent = ancestor.ParentUnitId;
        }
    }
    public async Task<OrganizationUnit> WriteUnitAsync(Guid tenant, Guid? id, OrganizationUnitInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        Rules.Require(input.UnitTypeId != Guid.Empty && !string.IsNullOrWhiteSpace(input.Name) && input.ParentUnitId != Guid.Empty, 400, "INVALID_UNIT");
        return await store.SerializedAsync(tenant, async () =>
        {
            var row = id is null ? new OrganizationUnit { OrganizationUnitId = Guid.NewGuid(), TenantId = tenant, Status = OrganizationUnitStatus.ACTIVE, CreatedAt = clock.GetUtcNow() } : await Unit(tenant, id.Value, ct);
            Rules.Require(row.Status != OrganizationUnitStatus.ARCHIVED, 409, "UNIT_ARCHIVED");
            row.UnitTypeId = input.UnitTypeId; row.ParentUnitId = input.ParentUnitId; row.Name = input.Name.Trim(); row.Description = input.Description;
            await ValidateUnit(row, ct); if (id is null) store.Add(row); await store.SaveAsync(ct); return row;
        }, ct);
    }
    public async Task<OrganizationUnit> UnitStateAsync(Guid tenant, Guid id, OrganizationUnitStatus target, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var row = await Unit(tenant, id, ct);
            Rules.Require(row.Status != OrganizationUnitStatus.ARCHIVED && Enum.IsDefined(target), 409, "INVALID_UNIT_TRANSITION");
            if (target == OrganizationUnitStatus.ACTIVE) await ValidateUnit(row, ct);
            else
            {
                Rules.Require((await store.ListAsync<OrganizationUnit>(x => x.TenantId == tenant && x.ParentUnitId == id && x.Status == OrganizationUnitStatus.ACTIVE, ct)).Count == 0,
                    409, "UNIT_HAS_ACTIVE_CHILDREN");
                Rules.Require((await store.ListAsync<OrganizationUnitMembership>(x => x.OrganizationUnitId == id && x.Status == OrganizationUnitMembershipStatus.ACTIVE, ct)).Count == 0,
                    409, "UNIT_HAS_ACTIVE_MEMBERS");
            }
            row.Status = target; await store.SaveAsync(ct); return row;
        }, ct);
    }
    public async Task<MembershipPage<UnitParticipation>> ParticipantsAsync(Guid tenant, Guid id, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); var unit = await Unit(tenant, id, ct);
        var rows = await store.PageAsync<OrganizationUnitMembership>(x => x.OrganizationUnitId == id, x => x.MembershipId, page, size, ct);
        var ids = rows.Items.Select(x => x.MembershipId).ToArray();
        var active = (await store.ListAsync<Membership>(x => x.TenantId == tenant && ids.Contains(x.MembershipId) && x.Status == MembershipStatus.ACTIVE, ct)).Select(x => x.MembershipId).ToHashSet();
        return new(rows.Items.Select(x => new UnitParticipation(x, unit.Status == OrganizationUnitStatus.ACTIVE && x.Status == OrganizationUnitMembershipStatus.ACTIVE && active.Contains(x.MembershipId))).ToArray(), page, size, rows.Total);
    }
    public async Task<OrganizationUnitMembership> ParticipationAsync(Guid tenant, Guid unitId, Guid membershipId, bool join, VersionCommand input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var unit = await Unit(tenant, unitId, ct);
            var member = await store.LockMembershipAsync(membershipId, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Version(member.Version, input.Version);
            var row = await store.FindAsync<OrganizationUnitMembership>(x => x.OrganizationUnitId == unitId && x.MembershipId == membershipId, ct);
            var now = clock.GetUtcNow();
            if (join)
            {
                MembershipManagementRules.Active(member.Status); Rules.Require(unit.Status == OrganizationUnitStatus.ACTIVE, 409, "UNIT_NOT_ACTIVE");
                await ValidateUnit(unit, ct);
                if (row?.Status == OrganizationUnitMembershipStatus.ACTIVE) return row;
                if (row is null) { row = new OrganizationUnitMembership { OrganizationUnitId = unitId, MembershipId = membershipId }; store.Add(row); }
                row.JoinedAt = now; row.LeftAt = null; row.Status = OrganizationUnitMembershipStatus.ACTIVE;
            }
            else
            {
                Rules.Require(row is not null, 404, "UNIT_MEMBERSHIP_NOT_FOUND");
                if (row!.Status == OrganizationUnitMembershipStatus.LEFT) return row;
                row.LeftAt = now; row.Status = OrganizationUnitMembershipStatus.LEFT;
            }
            // Composite row represents the current interval. Every join/leave remains immutable in MembershipHistory.
            store.Add(MembershipBillingRules.History(member, join ? "UNIT_JOINED" : "UNIT_LEFT", member.Status, actor.AccountId, now, $"OrganizationUnitId={unitId:D}"));
            store.Touch(member); await store.SaveAsync(ct); return row;
        }, ct);
    }
}
