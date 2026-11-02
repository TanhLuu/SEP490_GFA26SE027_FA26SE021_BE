using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Queries.BillingStatusPaidPending;
public sealed record BillingStatusPaidPendingQuery(Membership member) : IRequest<IReadOnlyList<MembershipPackageSubscription>>;
