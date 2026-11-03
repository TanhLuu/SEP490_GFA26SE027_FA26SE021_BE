using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferredForMembership;
public sealed record BillingStatusActivateDeferredForMembershipCommand(Membership member, IReadOnlyList<MembershipPackageSubscription> paid) : IRequest<int>;
