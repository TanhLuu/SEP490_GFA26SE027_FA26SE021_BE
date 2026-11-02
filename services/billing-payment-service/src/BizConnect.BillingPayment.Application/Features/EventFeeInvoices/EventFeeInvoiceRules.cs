using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
public static class EventFeeInvoiceRules
{
    public static string Description(Guid eventId) => $"Event Fee for event {eventId:D}";
}
