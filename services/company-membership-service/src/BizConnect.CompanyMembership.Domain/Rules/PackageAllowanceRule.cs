using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Domain.Rules;

// Supported business operations, not administrator-defined billing rules.
// Numeric allowances belong to the purchased package version, never this metadata.
public sealed record PackageAllowanceRule(string Code, string FieldName, string Name, string Description,
    string Unit, bool IsConcurrent, string SourceService)
{
    public string PeriodLabel => IsConcurrent ? "cùng lúc" : "mỗi tháng";
    public long? Limit(IPackageAllowances package) => Code switch
    {
        PackageAllowances.AiQuestions => package.AiQuestionsPerMonth,
        PackageAllowances.Connections => package.ConnectionRequestsPerMonth,
        PackageAllowances.Meetings => package.MeetingRequestsPerMonth,
        PackageAllowances.OpenNeeds => package.MaxOpenBusinessNeeds,
        _ => throw new InvalidOperationException("Unsupported membership allowance.")
    };
}
