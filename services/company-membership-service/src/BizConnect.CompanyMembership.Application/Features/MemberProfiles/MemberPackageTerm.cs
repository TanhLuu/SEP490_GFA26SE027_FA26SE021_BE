using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
/// <param name="ReplacedAt">When the term stopped early (a package change, leaving or termination); null while it runs its course.</param>
public sealed record MemberPackageTerm(string PackageName, PackageSubscriptionStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, Guid? BillingInvoiceId, DateTimeOffset? ReplacedAt = null);
