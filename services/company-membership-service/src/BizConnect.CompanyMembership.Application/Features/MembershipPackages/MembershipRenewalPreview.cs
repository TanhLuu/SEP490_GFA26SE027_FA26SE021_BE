using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed record MembershipRenewalPreview(Guid SubscriptionId, MembershipPackageVersion CurrentConfiguration, MembershipPackageVersion RenewalConfiguration, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PriceChanged, bool BenefitsChanged);
