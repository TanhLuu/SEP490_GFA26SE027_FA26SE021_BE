using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling;
public abstract class BillingInvoiceIssuedHandlerContext(ICompanyDataStore store, IBillingMembershipFeeClient billing, TimeProvider clock, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBillingMembershipFeeClient billing = billing;
    protected readonly TimeProvider clock = clock;
    protected readonly MediatR.ISender mediator = mediator;
    public const string EventType = "billing.membership_fee.invoice_issued.v1";
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
}
