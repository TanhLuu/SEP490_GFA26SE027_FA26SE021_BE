using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;
public sealed class SavePackageCommandHandler(MembershipCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, IPlatformMembershipQuota? platformQuota = null) : IRequestHandler<SavePackageCommand, MembershipPackageView>
{
    public async Task<MembershipPackageView> Handle(SavePackageCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return MembershipPackageView.From(r);
    }

    private Task<MembershipPackage> HandleCoreAsync(SavePackageCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PackageId;
        var input = request.Input;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            await actor.AssociationAsync(tenantId, ct);
            Rules.Require(!string.IsNullOrWhiteSpace(input.Code) && input.Code.Length <= 80 && !input.Code.Any(char.IsControl) && !string.IsNullOrWhiteSpace(input.Name) && input.Name.Length <= 150 && !input.Name.Any(char.IsControl) && (input.Description is null || input.Description.Length <= 4000 && !input.Description.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'))), 400, "INVALID_PACKAGE_DETAILS");
            var now = clock.GetUtcNow();
            var package = id is null ? new MembershipPackage
            {
                PackageId = Guid.NewGuid(),
                TenantId = tenantId,
                Status = ActiveStatus.ACTIVE,
                CreatedAt = now
            }

            : await actions.PackageAsync(tenantId, id.Value, ct);
            Rules.Require(await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.Code == input.Code && x.PackageId != package.PackageId, ct) is null, 409, "PACKAGE_CODE_ALREADY_EXISTS");
            Rules.Require(input.Price > 0 && input.Price <= 9999999999999999m && decimal.Round(input.Price, 2) == input.Price, 400, "INVALID_PACKAGE_PRICE");
            Rules.Require(input.BillingCycle is "MONTHLY" or "YEARLY", 400, "INVALID_PACKAGE_CYCLE");
            Rules.Require(MembershipPackagePromotionRules.Payable(input.Price), 400, "PACKAGE_PRICE_OUT_OF_RANGE");
            Rules.Require(package.BillingCycle is null || package.BillingCycle == input.BillingCycle, 409, "PACKAGE_CYCLE_IMMUTABLE");
            if (id is not null)
            {
                // A fixed-amount promotion that is running or scheduled must still leave something to pay.
                var open = await store.ListAsync<MembershipPackagePromotion>(x => x.PackageId == package.PackageId && x.EndedAt == null && x.EndsAt > now, ct);
                Rules.Require(open.Where(x => x.DiscountType == PromotionDiscountType.AMOUNT).All(x => x.DiscountValue < input.Price), 409, "PROMOTION_DISCOUNT_EXCEEDS_PRICE");
                // A running or scheduled promotion must still leave a payable amount PayOS accepts at the new price.
                Rules.Require(open.All(x => MembershipPackagePromotionRules.Payable(input.Price - MembershipPackagePromotionRules.Discount(x, input.Price))), 400, "PROMOTION_PRICE_OUT_OF_RANGE");
            }

            // Only this package limits AI questions, so its number is never left open.
            Rules.Require(input.AiQuestionsPerMonth is not null && PackageAllowances.Rules.All(rule => rule.Limit(input)is null or >= 0), 400, "INVALID_PACKAGE_ALLOWANCE");
            if (input.AiQuestionsPerMonth is> 0)
            {
                Rules.Require(platformQuota is not null, 503, "PLATFORM_QUOTA_UNAVAILABLE");
                Rules.Require(await platformQuota!.AiAssistantEnabledAsync(tenantId, ct), 422, "AI_ASSISTANT_NOT_INCLUDED");
            }

            package.Price = input.Price;
            package.BillingCycle = input.BillingCycle;
            package.CurrentVersion++;
            var offer = new MembershipPackageVersion
            {
                PackageVersionId = Guid.NewGuid(),
                PackageId = package.PackageId,
                Version = package.CurrentVersion,
                Name = input.Name,
                Description = input.Description,
                Price = input.Price,
                BillingCycle = input.BillingCycle,
                CreatedAt = now
            };
            offer.AiQuestionsPerMonth = input.AiQuestionsPerMonth;
            offer.ConnectionRequestsPerMonth = input.ConnectionRequestsPerMonth;
            offer.MeetingRequestsPerMonth = input.MeetingRequestsPerMonth;
            offer.MaxOpenBusinessNeeds = input.MaxOpenBusinessNeeds;
            MembershipCatalogActions.ApplyAllowances(package, offer);
            package.CurrentVersionId = offer.PackageVersionId;
            store.Add(offer);
            package.Code = input.Code;
            package.Name = input.Name;
            package.Description = input.Description;
            package.UpdatedAt = now;
            if (id is null)
            {
                // Every package has a price: without an account that can receive it, the package is kept off sale.
                if (!await billing.CanReceiveAsync(tenantId, ct))
                    package.Status = ActiveStatus.INACTIVE;
                store.Add(package);
            }

            await store.SaveAsync(ct);
            return package;
        }, ct);
    }
}
