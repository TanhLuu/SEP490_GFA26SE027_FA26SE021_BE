using System.Data;
using System.Security.Cryptography;
using System.Text;
using BizConnect.BillingPayment.Application.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.BillingPayment.Infrastructure.Persistence;
public sealed class InsightsReader(BillingPaymentDbContext db):IInsightsReader {
 private const string Producer="billing-payment-service";
 private static Guid EvidenceId(string channel,Guid source,Guid? tenant)=>new(SHA256.HashData(Encoding.UTF8.GetBytes($"{Producer}:{channel}:{source:D}:{tenant}" )).AsSpan(0,16));
 private static DateTimeOffset Micro(DateTimeOffset value)=>new(value.UtcTicks/10*10,TimeSpan.Zero);
 private static InsightEvidence Evidence(string channel,Guid source,Guid? tenant,string category,string action,string resource,Guid resourceId,DateTimeOffset at,Guid? actor=null)=>new(EvidenceId(channel,source,tenant),Producer,$"{Producer}.{channel}.v1",1,tenant,category,action,resource,resourceId,"SUCCESS",actor,null,at);
 // Cursor is the ORIGINAL owner UUID, never a timestamp/lookback. A full bounded
 // scan is replayed each operator cycle; late commits are picked up next cycle.
 private static InsightEvidencePage Page(IReadOnlyList<(Guid Source,InsightEvidence Value)> rows,int size)=>new(rows.Take(size).Select(x=>x.Value).ToArray(),rows.Count>size?rows[size-1].Source:null);
 public async Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct){
  if(start.Offset!=TimeSpan.Zero||end.Offset!=TimeSpan.Zero||start.TimeOfDay!=TimeSpan.Zero||end-start!=TimeSpan.FromDays(1))throw new ArgumentException("Invalid day.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
  var captured=await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
  var current=start<=captured && captured<end;
  var rows=new List<InsightMetric>();
  void Add(string code,decimal value,string? currency=null,string dimension="NONE",Guid? id=null,string? label=null)=>rows.Add(new(Producer,code,tenant,dimension,id,label,value,currency,start,end,captured));
  if(tenant is null)throw new ArgumentException("Tenant scope required.");
  if(current){Add("INVOICE_PAID",await db.Invoices.CountAsync(x=>x.TenantId==tenant&&x.Status==BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PAID,ct));
   Add("INVOICE_UNPAID",await db.Invoices.CountAsync(x=>x.TenantId==tenant&&(x.Status==BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.ISSUED||x.Status==BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.OVERDUE||x.Status==BizConnect.BillingPayment.Domain.Enums.InvoiceStatus.PARTIALLY_PAID),ct));}
  // Sum successful verified allocations, not invoice face values or provider intent.
  var payments=await (from a in db.PaymentAllocations join t in db.PaymentTransactions on a.PaymentTransactionId equals t.PaymentTransactionId join i in db.Invoices on a.InvoiceId equals i.InvoiceId where i.TenantId==tenant&&t.TransactionType==BizConnect.BillingPayment.Domain.Enums.TransactionType.PAYMENT&&t.Status==BizConnect.BillingPayment.Domain.Enums.PaymentTransactionStatus.SUCCEEDED&&t.VerifiedAt!=null&&t.VerifiedAt>=start&&t.VerifiedAt<end group a by t.Currency into g select new{Currency=g.Key,Amount=g.Sum(a=>a.AllocatedAmount)}).OrderBy(x=>x.Currency).Take(101).ToArrayAsync(ct);
  if(payments.Length>100)throw new InvalidOperationException("Currency limit exceeded.");foreach(var payment in payments)Add("PAYMENT_COLLECTED",payment.Amount,payment.Currency);
  await tx.CommitAsync(ct);return rows;
 }
 public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
  if(size is <1 or >100||tenant==Guid.Empty||after==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
  if(tenant is null||channel!="invoice-history")throw new ArgumentException("Unsupported evidence channel.");
  var source=await (from h in db.InvoiceStatusHistories.AsNoTracking() join i in db.Invoices on h.InvoiceId equals i.InvoiceId where i.TenantId==tenant&&(after==null||h.InvoiceStatusHistoryId.CompareTo(after.Value)>0) orderby h.InvoiceStatusHistoryId select new{h.InvoiceStatusHistoryId,h.InvoiceId,h.ToStatus,h.ChangedAt}).Take(size+1).ToArrayAsync(ct);
  return Page(source.Select(h=>(h.InvoiceStatusHistoryId,Evidence(channel,h.InvoiceStatusHistoryId,tenant,"PAYMENT","Invoice_"+h.ToStatus,"Invoice",h.InvoiceId,h.ChangedAt))).ToArray(),size);
 }
}
