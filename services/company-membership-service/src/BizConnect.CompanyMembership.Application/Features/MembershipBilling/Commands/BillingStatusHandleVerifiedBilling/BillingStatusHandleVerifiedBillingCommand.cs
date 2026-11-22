using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
public sealed record BillingStatusHandleVerifiedBillingCommand(BillingInvoiceEvent message, int? expectedRetryCount = null) : IRequest<BillingEventResult>;
