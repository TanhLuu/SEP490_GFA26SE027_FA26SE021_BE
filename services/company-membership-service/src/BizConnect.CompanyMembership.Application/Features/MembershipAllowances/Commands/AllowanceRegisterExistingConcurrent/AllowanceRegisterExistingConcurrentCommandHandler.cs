using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;
public sealed class AllowanceRegisterExistingConcurrentCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceRegisterExistingConcurrentCommand, int>
{
    public Task<int> Handle(AllowanceRegisterExistingConcurrentCommand request, CancellationToken ct)
    {
        var input = request.input;
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var references = input.SourceReferences ?? throw new BusinessException(400, "INVALID_BENEFIT_REQUEST");
            Rules.Require(references.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 200), 400, "INVALID_BENEFIT_REQUEST");
            var(member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var rule = PackageAllowances.Find(input.BenefitCode) ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
            Rules.Require(rule.SourceService == input.SourceService && rule.IsConcurrent, 403, "BENEFIT_CALLER_FORBIDDEN");
            var period = MembershipAllowanceFields.Period(rule, member, clock.GetUtcNow());
            var rows = (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId && x.BenefitCode == input.BenefitCode && x.SourceService == input.SourceService, ct)).ToList();
            var count = 0;
            foreach (var reference in references.Distinct())
            {
                if (rows.Any(x => x.SourceReference == reference && (x.Quantity > 0 || x.IsReleaseTombstone)))
                    continue;
                // Source-owned resources already ACTIVE before rollout are accounted for even above a new limit.
                // Never remove in-flight reservations while reconciling a source snapshot.
                var operation = OperationKey(input.SourceService, $"baseline:{input.TenantId:N}:{input.CompanyId:N}:{input.BenefitCode}:{reference}");
                var row = new MembershipAllowanceUsage
                {
                    Id = Guid.NewGuid(),
                    TenantId = input.TenantId,
                    CompanyId = input.CompanyId,
                    MembershipId = member.MembershipId,
                    SubscriptionId = term.SubscriptionId,
                    BenefitCode = rule.Code,
                    PeriodStart = period.Start,
                    PeriodEnd = period.End,
                    Quantity = 1,
                    RequestedQuantity = 1,
                    SourceService = input.SourceService,
                    SourceReference = reference,
                    OperationKey = operation,
                    IdempotencyKey = operation + ":" + rows.Count(x => x.OperationKey == operation).ToString("D10"),
                    Allowed = true,
                    UsedSnapshot = rows.Where(x => x.PeriodStart == period.Start).Sum(x => x.Quantity) + 1,
                    CreatedAt = clock.GetUtcNow()
                };
                store.Add(row);
                rows.Add(row);
                count++;
            }

            await store.SaveAsync(ct);
            return count;
        }, ct);
    }
}
