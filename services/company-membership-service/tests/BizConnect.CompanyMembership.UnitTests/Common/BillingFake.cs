using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeBilling : IBillingMembershipFeeClient
{
    public Dictionary<Guid,BillingInvoiceReference> Invoices { get; } = [];
    public List<MembershipFeeInvoiceRequestV1> Creates { get; } = [];
    public List<(Guid Tenant,Guid Source)> Reads { get; } = [];
    public List<(Guid Tenant,Guid Source,Guid Company,string Reason)> Cancellations { get; } = [];
    public bool CanReceive { get; set; } = true;
    public Task<bool> CanReceiveAsync(Guid tenant,CancellationToken ct) => Task.FromResult(CanReceive);
    public Exception? CreateFailure { get; set; }
    public Exception? ReadFailure { get; set; }
    public Exception? CancelFailure { get; set; }
    public BillingInvoiceReference? CreateResult { get; set; }
    public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request,CancellationToken ct)
    {
        Creates.Add(request); if(CreateFailure is not null) throw CreateFailure; if(CreateResult is not null) return Task.FromResult(CreateResult);
        if(Invoices.TryGetValue(request.MembershipFeeObligationId,out var previous)) return Task.FromResult(previous);
        var invoice=new BillingInvoiceReference(Guid.NewGuid(),request.TenantId,"MEMBERSHIP_FEE",request.MembershipFeeObligationId,"COMPANY",request.CompanyId,"TENANT",request.TenantId,request.DueAt,"ISSUED"); Invoices.Add(invoice.SourceId,invoice); return Task.FromResult(invoice);
    }
    public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenant,Guid source,CancellationToken ct) { Reads.Add((tenant,source)); if(ReadFailure is not null) throw ReadFailure; return Task.FromResult(Invoices.TryGetValue(source,out var row) && row.TenantId==tenant ? row : null); }
    public Task CancelAsync(Guid tenant,Guid source,Guid company,string reason,CancellationToken ct)
    {
        Cancellations.Add((tenant,source,company,reason)); if(CancelFailure is not null) throw CancelFailure;
        if(Invoices.TryGetValue(source,out var row)) { Rules.Require(row.TenantId==tenant && row.PayerId==company,409,"BILLING_CORRELATION_MISMATCH"); Rules.Require(row.Status!="PAID",409,"PACKAGE_PAYMENT_ALREADY_COLLECTED"); Invoices[source]=row with { Status="VOID" }; }
        return Task.CompletedTask;
    }
}
