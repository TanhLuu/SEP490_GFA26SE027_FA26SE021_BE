using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceReadUsage;
public sealed class AllowanceReadUsageQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceReadUsageQuery, MembershipAllowancesView>
{
    public async Task<MembershipAllowancesView> Handle(AllowanceReadUsageQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var company = request.company;
        var(member, term) = await ActiveAsync(tenant, company, ct);
        var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(503, "PACKAGE_VERSION_NOT_FOUND");
        var entries = await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId, ct);
        var questionCap = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceQuestionLimit.AllowanceQuestionLimitQuery(tenant), ct);
        var views = PackageAllowances.Rules.Select(rule =>
        {
            var limit = rule.Code == PackageAllowances.AiQuestions ? Math.Min(version.AiQuestionsPerMonth ?? questionCap, questionCap) : rule.Limit(version);
            var period = MembershipAllowanceFields.Period(rule, member, clock.GetUtcNow());
            var used = rule.Code == PackageAllowances.AiQuestions ? MonthlyQuestionUsage.Count(entries.Where(x => x.BenefitCode == rule.Code).ToArray(), period.Start, period.End!.Value) : entries.Where(x => x.BenefitCode == rule.Code && x.PeriodStart == period.Start).Sum(x => x.Quantity);
            return new MembershipAllowanceView(rule.FieldName, rule.Name, rule.Unit, limit, used, limit is { } maximum ? Math.Max(0, maximum - used) : null, period.End);
        }).ToArray();
        return new(tenant, company, member.MembershipId, term.SubscriptionId, views, assistant is not null && questionCap > 0 && version.AiQuestionsPerMonth is not 0 ? await assistant.MaxQuestionCharsAsync(tenant, ct) : null);
    }
}
