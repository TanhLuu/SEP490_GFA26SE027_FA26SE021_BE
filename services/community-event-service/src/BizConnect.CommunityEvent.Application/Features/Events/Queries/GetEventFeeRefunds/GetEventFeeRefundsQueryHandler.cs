using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefunds;
public sealed class GetEventFeeRefundsQueryHandler(IParticipantDirectory names, IEventStore repository, IEventRegistrationStore registrationStore, ICommunityAccessAuthorizer authorizer, IEventFeeRefunds refunds) : IRequestHandler<GetEventFeeRefundsQuery, PageResult<EventRegistrationDto>>
{
    /// <summary>Billing answers at most this many registrations per lookup.</summary>
    private const int LookupBatch = 500;

    public async Task<PageResult<EventRegistrationDto>> Handle(GetEventFeeRefundsQuery message, CancellationToken ct)
    {
        var (tenant, id, page) = (message.Tenant, message.Id, message.Page);
        EventAccessRules.Manage(authorizer, tenant, true);
        var e = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (e.Status != EventStatus.CANCELLED || !e.PaymentRequired)
            return new([], 0, page.Page, page.PageSize);
        // Only Billing knows which invoices were paid, so the whole event is matched before it is paged.
        var invoiced = (await registrationStore.LifecycleRegistrationsAsync(id, ct)).Where(r => r.BillingInvoiceId is not null).ToArray();
        var payments = new Dictionary<Guid, EventFeePayment>();
        foreach (var batch in invoiced.Select(r => r.RegistrationId).Chunk(LookupBatch))
            foreach (var payment in await refunds.PaymentsAsync(tenant, batch, ct))
                payments[payment.RegistrationId] = payment;
        var paid = invoiced.Where(r => payments.ContainsKey(r.RegistrationId)).ToArray();
        var items = paid.Skip(page.Offset).Take(page.PageSize).ToArray();
        var directory = await names.ReadAsync(tenant, [], items.Select(r => r.CompanyId).Distinct().ToArray(), ct);
        return new(items.Select(r => EventRegistrationDto.From(r) with
        {
            CompanyName = directory.FirstOrDefault(n => n.CompanyId == r.CompanyId)?.CompanyName,
            AccountName = directory.FirstOrDefault(n => n.AccountId == r.AccountId)?.AccountName,
            Payment = payments[r.RegistrationId]
        }).ToArray(), paid.Length, page.Page, page.PageSize);
    }
}
