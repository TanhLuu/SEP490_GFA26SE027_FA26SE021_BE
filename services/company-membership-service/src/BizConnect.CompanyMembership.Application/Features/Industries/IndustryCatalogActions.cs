using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Industries;
public sealed class IndustryCatalogActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, BizConnect.Caching.IReadCache? cache = null)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ICompanyQueryStore queries = queries;
    private readonly BizConnect.Caching.IReadCache? cache = cache;
    // Shared with company assignments so a new assignment cannot race deactivation/deletion.
    public static readonly Guid LockId = Guid.Parse("a692b83d-03f3-4817-8104-2f4b19730001");
    public async Task<Industry> FindAsync(Guid id, CancellationToken ct) => await store.FindAsync<Industry>(x => x.IndustryId == id, ct) ?? throw new BusinessException(404, "INDUSTRY_NOT_FOUND");
}
