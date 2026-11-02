using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
public sealed record BillingStatusHandleVerifiedBillingCommand(BillingInvoiceEvent message, int? expectedRetryCount = null) : IRequest<BillingEventResult>;
