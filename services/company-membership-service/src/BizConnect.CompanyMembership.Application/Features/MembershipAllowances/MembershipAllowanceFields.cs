using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public static class MembershipAllowanceFields
{
    public static IReadOnlyList<AllowanceField> All { get; } = PackageAllowances.Rules.Select(rule => new AllowanceField(rule.FieldName, rule.Name, rule.Description, rule.Unit, rule.Code == PackageAllowances.AiQuestions ? "Để trống: theo hạn mức gói hiệp hội. 0: không cho dùng." : "Để trống: không giới hạn. 0: không cho dùng.")).ToArray();

    public static (DateTimeOffset Start, DateTimeOffset? End) Period(PackageAllowanceRule rule, Membership member, DateTimeOffset now)
    {
        if (rule.IsConcurrent)
            return (member.CreatedAt, null);
        var month = BizConnect.Time.VietnamTime.Month(now);
        // Approval clears ActivatedAt on rejoin. Payment sets it once, renewals preserve it.
        var start = member.ActivatedAt is { } activated && activated > month.Start ? activated : month.Start;
        return (start, month.End);
    }
}
