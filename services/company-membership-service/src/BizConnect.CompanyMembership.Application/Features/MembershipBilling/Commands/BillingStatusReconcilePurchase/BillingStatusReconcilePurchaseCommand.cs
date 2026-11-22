using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;
public sealed record BillingStatusReconcilePurchaseCommand(Guid subscriptionId) : IRequest;
