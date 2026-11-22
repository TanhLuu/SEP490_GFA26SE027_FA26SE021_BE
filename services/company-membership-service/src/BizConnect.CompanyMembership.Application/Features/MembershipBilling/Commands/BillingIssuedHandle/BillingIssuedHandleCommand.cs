using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle;
public sealed record BillingIssuedHandleCommand(BillingInvoiceEvent message) : IRequest<BillingEventResult>;
