using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record AllowanceField(string FieldName, string Name, string Description, string Unit, string Hint);
public sealed record AllowanceConsumeInput(Guid TenantId, Guid CompanyId, string BenefitCode, long Quantity,
    string IdempotencyKey, string SourceService, string SourceReference, Guid? ConsumptionId = null);
public sealed record AllowanceBaselineInput(Guid TenantId, Guid CompanyId, string BenefitCode,
    string SourceService, IReadOnlyList<string> SourceReferences);
public sealed record AllowanceDecision(bool Allowed, long? Limit, long Used, long? Remaining,
    DateTimeOffset? PeriodEnd, string? Code = null, bool Duplicate = false, Guid? ConsumptionId = null);
public sealed record MembershipAllowanceView(string FieldName, string Name, string Unit,
    long? Limit, long Used, long? Remaining, DateTimeOffset? PeriodEnd);
public sealed record MembershipAllowancesView(Guid TenantId, Guid CompanyId, Guid MembershipId,
    Guid SubscriptionId, IReadOnlyList<MembershipAllowanceView> Allowances, int? MaxQuestionChars = null);

public static class MembershipAllowanceFields
{
    public static IReadOnlyList<AllowanceField> All { get; } = PackageAllowances.Rules.Select(rule =>
        new AllowanceField(rule.FieldName, rule.Name, rule.Description, rule.Unit,
            rule.Code == PackageAllowances.AiQuestions ? "Để trống: theo hạn mức gói hiệp hội. 0: không cho dùng."
                : "Để trống: không giới hạn. 0: không cho dùng.")).ToArray();
    public static (DateTimeOffset Start, DateTimeOffset? End) Period(PackageAllowanceRule rule,
        Membership member, DateTimeOffset now)
    {
        if (rule.IsConcurrent) return (member.CreatedAt, null);
        var month = BizConnect.Time.VietnamTime.Month(now);
        return (month.Start, month.End);
    }
}
