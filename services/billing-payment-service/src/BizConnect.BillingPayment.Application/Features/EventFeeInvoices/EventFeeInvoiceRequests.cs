using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices;

// Community & Event service ingress only (service-authenticated internal controller).
public sealed record CreateEventFeeInvoiceCommand(EventFeeInvoiceRequestV1 Request) : ICommand<MembershipFeeInvoiceOutcome>;
public sealed record EventFeeConfigurationQuery(Guid Tenant, Guid EventId) : IQuery<EventFeeConfigurationV1>;
public sealed record EventFeeInvoiceBySourceQuery(Guid Registration, Guid Tenant) : IQuery<InvoiceResultV1>;

public sealed class EventFeeInvoiceHandlers(EventFeeInvoiceService service) :
    IRequestHandler<CreateEventFeeInvoiceCommand, MembershipFeeInvoiceOutcome>,
    IRequestHandler<EventFeeConfigurationQuery, EventFeeConfigurationV1>,
    IRequestHandler<EventFeeInvoiceBySourceQuery, InvoiceResultV1>
{
    public Task<MembershipFeeInvoiceOutcome> Handle(CreateEventFeeInvoiceCommand request, CancellationToken ct) => service.CreateAsync(request.Request, ct);
    public Task<EventFeeConfigurationV1> Handle(EventFeeConfigurationQuery request, CancellationToken ct) => service.ConfigurationAsync(request.Tenant, request.EventId, ct);
    public Task<InvoiceResultV1> Handle(EventFeeInvoiceBySourceQuery request, CancellationToken ct) => service.BySourceAsync(request.Registration, request.Tenant, ct);
}
