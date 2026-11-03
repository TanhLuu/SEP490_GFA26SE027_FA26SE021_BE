using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed record MemberPackageTerm(string PackageName, PackageSubscriptionStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, Guid? BillingInvoiceId);
