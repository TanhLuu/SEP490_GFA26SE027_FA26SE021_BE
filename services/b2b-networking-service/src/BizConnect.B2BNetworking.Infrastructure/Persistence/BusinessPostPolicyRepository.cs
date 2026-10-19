using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class BusinessPostPolicyRepository(B2BNetworkingDbContext db) : IBusinessPostPolicyRepository
{
    public async Task<BusinessPostPolicy> ReadAsync(CancellationToken ct) =>
        await db.BusinessPostPolicies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, ct)
            ?? throw new RequestFailure(503, "POST_POLICY_NOT_CONFIGURED");
    public async Task<BusinessPostPolicy> SaveAsync(BusinessPostPolicyInput input, Guid account, DateTimeOffset now, CancellationToken ct)
    {
        var policy = await db.BusinessPostPolicies.SingleOrDefaultAsync(x => x.Id == 1, ct)
            ?? throw new RequestFailure(503, "POST_POLICY_NOT_CONFIGURED");
        policy.Update(input.DefaultLifetimeDays, input.ExpectedVersion, account, now);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new RequestFailure(409, "POST_POLICY_VERSION_CONFLICT"); }
        return policy;
    }
}
