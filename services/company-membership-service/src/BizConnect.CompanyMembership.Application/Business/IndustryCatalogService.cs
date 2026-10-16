using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class IndustryCatalogInput
{
    [Required, StringLength(80)] public string Code { get; init; } = "";
    [Required, StringLength(200)] public string Name { get; init; } = "";
    public Guid? ParentIndustryId { get; init; }
    [Required] public ActiveStatus? Status { get; init; }
}

public sealed class IndustryCatalogService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    // Shared with company assignments so a new assignment cannot race deactivation/deletion.
    public static readonly Guid LockId = Guid.Parse("a692b83d-03f3-4817-8104-2f4b19730001");

    public async Task<MembershipPage<Industry>> ListAsync(string? search, ActiveStatus? status, int page, int pageSize, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct); Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var term = search?.Trim().ToLowerInvariant() ?? "";
        return await store.PageAsync<Industry>(x => (status == null || x.Status == status) &&
            (term == "" || x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term)), x => x.IndustryId, page, pageSize, ct);
    }

    public async Task<Industry> GetAsync(Guid id, CancellationToken ct)
    { await actor.SuperAdminAsync(ct); return await FindAsync(id, ct); }

    public async Task<Industry> SaveAsync(Guid? id, IndustryCatalogInput input, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var code = input.Code.Trim().ToUpperInvariant(); var name = input.Name.Trim();
        Rules.Require(code.Length is >= 1 and <= 80 && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.') &&
            name.Length is >= 1 and <= 200, 400, "INVALID_INDUSTRY");
        Rules.Require(input.Status is { } status && Enum.IsDefined(status), 400, "INVALID_STATUS");
        return await store.SerializedAsync(LockId, async () =>
        {
            var item = id is { } existing ? await FindAsync(existing, ct) : new Industry { IndustryId = Guid.NewGuid() };
            Rules.Require(!(await store.ListAsync<Industry>(x => x.Code.ToUpper() == code && x.IndustryId != item.IndustryId, ct)).Any(), 409, "INDUSTRY_CODE_EXISTS");
            if (id is not null) Rules.Require(string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase), 409, "INDUSTRY_CODE_IMMUTABLE");
            var parentId = input.ParentIndustryId;
            var visited = new HashSet<Guid> { item.IndustryId };
            while (parentId is { } parent)
            {
                Rules.Require(visited.Add(parent), 400, "INDUSTRY_PARENT_CYCLE");
                var ancestor = await FindAsync(parent, ct);
                if (parent == input.ParentIndustryId && input.ParentIndustryId != item.ParentIndustryId)
                    Rules.Require(ancestor.Status == ActiveStatus.ACTIVE, 409, "INDUSTRY_PARENT_INACTIVE");
                parentId = ancestor.ParentIndustryId;
            }
            var changed = item.Name != name || item.Status != input.Status || item.ParentIndustryId != input.ParentIndustryId;
            item.Code = code; item.Name = name; item.Status = input.Status!.Value; item.ParentIndustryId = input.ParentIndustryId;
            if (id is null) store.Add(item);
            else if (changed)
            {
                // Downstream B2B/AI projections reject changed content at the same source version.
                var companyIds = (await store.ListAsync<CompanyIndustry>(x => x.IndustryId == item.IndustryId, ct)).Select(x => x.CompanyId).ToArray();
                foreach (var companyId in companyIds.Distinct())
                {
                    var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
                    company.UpdatedAt = clock.GetUtcNow(); store.Touch(company);
                }
            }
            await store.SaveAsync(ct); return item;
        }, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        await store.SerializedAsync(LockId, async () =>
        {
            var item = await FindAsync(id, ct);
            Rules.Require(await store.CountAsync<CompanyIndustry>(x => x.IndustryId == id, ct) == 0, 409, "INDUSTRY_IN_USE");
            Rules.Require(await store.CountAsync<Industry>(x => x.ParentIndustryId == id, ct) == 0, 409, "INDUSTRY_HAS_CHILDREN");
            store.Remove(item); await store.SaveAsync(ct); return true;
        }, ct);
    }
    private async Task<Industry> FindAsync(Guid id, CancellationToken ct) =>
        await store.FindAsync<Industry>(x => x.IndustryId == id, ct) ?? throw new BusinessException(404, "INDUSTRY_NOT_FOUND");
}
