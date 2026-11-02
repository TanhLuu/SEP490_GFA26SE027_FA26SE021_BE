using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries;
public abstract class IndustryCatalogContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly BizConnect.Caching.IReadCache? cache = cache;
    // Shared with company assignments so a new assignment cannot race deactivation/deletion.
    public static readonly Guid LockId = Guid.Parse("a692b83d-03f3-4817-8104-2f4b19730001");
    protected async Task<Industry> FindAsync(Guid id, CancellationToken ct) => await store.FindAsync<Industry>(x => x.IndustryId == id, ct) ?? throw new BusinessException(404, "INDUSTRY_NOT_FOUND");
}
