using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling;
public sealed class BillingInvoiceIssuedHandlerActions(ICompanyDataStore store, IBillingMembershipFeeClient billing, TimeProvider clock)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBillingMembershipFeeClient billing = billing;
    private readonly TimeProvider clock = clock;
    public const string EventType = "billing.membership_fee.invoice_issued.v1";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
}
