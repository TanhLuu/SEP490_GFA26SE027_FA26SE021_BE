using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public static class MembershipAllowanceFields
{
    public static IReadOnlyList<AllowanceField> All { get; } = PackageAllowances.Rules.Select(rule => new AllowanceField(rule.FieldName, rule.Name, rule.Description, rule.Unit, rule.Code == PackageAllowances.AiQuestions ? "Bắt buộc nhập. 0: không cho dùng." : "Để trống: không giới hạn. 0: không cho dùng.")).ToArray();

    /// <summary>Monthly benefits count from the start of the calendar month (Vietnam time) or of the paid term in use,
    /// whichever is later: a new, changed or renewed package starts with its full benefits.</summary>
    public static (DateTimeOffset Start, DateTimeOffset? End) Period(PackageAllowanceRule rule, Membership member, MembershipPackageSubscription term, DateTimeOffset now)
    {
        if (rule.IsConcurrent)
            return (member.CreatedAt, null);
        var month = BizConnect.Time.VietnamTime.Month(now);
        return (term.StartsAt is { } started && started > month.Start ? started : month.Start, month.End);
    }
}
