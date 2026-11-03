using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
/// <summary>Question month follows the original consumption time, including compensations posted later.

/// This also preserves consumption recorded before the deployment changed its clock from UTC to Vietnam.</summary>
public static class MonthlyQuestionUsage
{
    public static long Count(IReadOnlyList<MembershipAllowanceUsage> entries, DateTimeOffset start, DateTimeOffset end)
    {
        var charges = entries.Where(x => x.ReleasesUsageId == null && x.Quantity > 0 && x.CreatedAt >= start && x.CreatedAt < end).ToArray();
        var ids = charges.Select(x => x.Id).ToHashSet();
        return charges.Sum(x => x.Quantity) + entries.Where(x => x.ReleasesUsageId is { } id && ids.Contains(id)).Sum(x => x.Quantity);
    }

    public static async Task<long> ReadAsync(ICompanyDataStore store, Guid tenant, Guid? membership, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var charges = await store.ListAsync<MembershipAllowanceUsage>(x => x.TenantId == tenant && (membership == null || x.MembershipId == membership) && x.BenefitCode == "AI_ASSISTANT_QUESTION" && x.ReleasesUsageId == null && x.Quantity > 0 && x.CreatedAt >= start && x.CreatedAt < end, ct);
        if (charges.Count == 0)
            return 0;
        var ids = charges.Select(x => x.Id).ToArray();
        var releases = await store.ListAsync<MembershipAllowanceUsage>(x => x.TenantId == tenant && x.BenefitCode == "AI_ASSISTANT_QUESTION" && x.ReleasesUsageId != null && ids.Contains(x.ReleasesUsageId.Value), ct);
        return charges.Sum(x => x.Quantity) + releases.Sum(x => x.Quantity);
    }
}
