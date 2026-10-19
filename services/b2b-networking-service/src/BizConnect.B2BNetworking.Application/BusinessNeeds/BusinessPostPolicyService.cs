using BizConnect.B2BNetworking.Domain;
using System.Text.Json.Serialization;

namespace BizConnect.B2BNetworking.Application.BusinessNeeds;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BusinessPostPolicyInput(int DefaultLifetimeDays, [property: JsonRequired] long ExpectedVersion);
public sealed record PostDisplayPolicyView(int DefaultLifetimeDays, long Version, DateTimeOffset? UpdatedAt);
public interface IBusinessPostPolicyRepository
{
    Task<BusinessPostPolicy> ReadAsync(CancellationToken ct);
    Task<BusinessPostPolicy> SaveAsync(BusinessPostPolicyInput input, Guid account, DateTimeOffset now, CancellationToken ct);
}
public sealed class BusinessPostPolicyService(IBusinessPostPolicyRepository repository, ICurrentActor actor, IClock clock)
{
    private Guid Access(bool admin)
    {
        if (actor.AccountId is not { } account) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (admin ? actor.Role != "SUPER_ADMIN" || actor.ScopeType != "PLATFORM"
            : actor.Role != "BUSINESS_OWNER" || actor.ScopeType != "COMPANY")
            throw new RequestFailure(403, "POST_POLICY_ACCESS_DENIED");
        return account;
    }
    public async Task<PostDisplayPolicyView> ReadAsync(bool admin, CancellationToken ct)
    { Access(admin); var policy = await repository.ReadAsync(ct); return new(policy.DefaultLifetimeDays, policy.Version, policy.UpdatedAt); }
    public async Task<PostDisplayPolicyView> SaveAsync(BusinessPostPolicyInput input, CancellationToken ct)
    {
        var account = Access(true);
        if (input.ExpectedVersion < 0) throw new RequestFailure(400, "INVALID_POST_POLICY");
        var policy = await BusinessNeedExecution.RunAsync(() => repository.SaveAsync(input, account, clock.UtcNow, ct));
        return new(policy.DefaultLifetimeDays, policy.Version, policy.UpdatedAt);
    }
}
