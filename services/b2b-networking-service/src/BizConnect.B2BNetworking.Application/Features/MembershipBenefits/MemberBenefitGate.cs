using BizConnect.B2BNetworking.Application.Common;

namespace BizConnect.B2BNetworking.Application.Features.MembershipBenefits;

public sealed record MemberBenefitRequest(Guid TenantId, Guid CompanyId, string BenefitCode, long Quantity,
    string IdempotencyKey, string SourceService, string SourceReference);
public sealed record MemberBenefitResult(bool Allowed, long? Limit, long Used, long? Remaining, DateTimeOffset? PeriodEnd);
public interface IMemberBenefitBoundary
{
    Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct);
    Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct);
    Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct);
}
public interface IMemberBenefitReleaseQueue { Task EnqueueAsync(MemberBenefitRequest request, CancellationToken ct); }

public sealed class MemberBenefitGate(IMemberBenefitBoundary boundary, IMemberBenefitReleaseQueue queue)
{
    public static MemberBenefitRequest Reservation(Guid tenant, Guid company, string code, string key, string reference) =>
        new(tenant, company, code, 1, key, "b2b-networking-service", reference);
    public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct) =>
        boundary.RegisterExistingAsync(tenant, company, code, references, ct);
    public async Task ReleaseEventuallyAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        try { await boundary.ReleaseAsync(request, ct); }
        catch (Exception error) when (error is RequestFailure or OperationCanceledException)
        {
            // Queue identifiers only in a fresh transaction, including compensation after the business transaction rolled back.
            await queue.EnqueueAsync(request, CancellationToken.None);
        }
    }
    public async Task<T> ExecuteAsync<T>(IReadOnlyList<MemberBenefitRequest> requests, Func<Task<T>> action,
        CancellationToken ct, Func<T, bool>? committedReservation = null)
    {
        var attempted = new List<MemberBenefitRequest>();
        try
        {
            foreach (var request in requests)
            {
                attempted.Add(request);
                var decision = await boundary.ConsumeAsync(request, ct);
                if (!decision.Allowed) throw new RequestFailure(403, "MEMBERSHIP_BENEFIT_LIMIT_REACHED");
            }
            var result = await action();
            if (committedReservation is not null && !committedReservation(result))
                foreach (var request in attempted)
                    await ReleaseEventuallyAsync(request with { IdempotencyKey = "compensate:" + Guid.NewGuid().ToString("N") }, CancellationToken.None);
            return result;
        }
        catch
        {
            foreach (var request in attempted)
                await ReleaseEventuallyAsync(request with { IdempotencyKey = "compensate:" + Guid.NewGuid().ToString("N") }, CancellationToken.None);
            throw;
        }
    }
}
