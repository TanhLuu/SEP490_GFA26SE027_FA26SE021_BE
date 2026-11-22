using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.Audit;

public static class AuditRules
{
    public static void Validate(AuditFilter f)
    {
        ReportingRules.Period(f.Start,f.End); ReportingRules.Page(f.Page,f.Size);
        ReportingRules.Require(f.Category is null || (Enum.TryParse<AuditCategory>(f.Category, out var category) && Enum.IsDefined(category) && category.ToString() == f.Category));
        ReportingRules.Require(f.Result is null or "SUCCESS" or "FAILURE" or "DENIED");
        ReportingRules.Require(new[]{f.Action,f.ResourceType}.All(x=>x is null || x.Length is >0 and <=200));
        ReportingRules.Require(f.Search is null || f.Search.Length <= 200);
    }
}
