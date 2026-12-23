using System.Globalization;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Exceptions;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.AssociationObligations.Commands.RecordRefundForAssociation;
/// <summary>The Super Admin records a refund paid outside BizConnect for a suspended association; no money is moved here.</summary>
public sealed record RecordRefundForAssociationCommand(Guid TenantId, Guid EventId, Guid RegistrationId, RecordRefundForAssociationRequest Request) : ICommand<EventFeePayment>;

public sealed class RecordRefundForAssociationCommandHandler(IEventStore events, IEventRegistrationStore registrations, IEventFeeRefunds refunds, IOutboxStore outbox,
    ICommunityUnitOfWork unit, ICurrentActor actor, ICommunityPackagePolicy tenants, TimeProvider clock) : IRequestHandler<RecordRefundForAssociationCommand, EventFeePayment>
{
    private const int ReferenceMaxLength = 100;

    public async Task<EventFeePayment> Handle(RecordRefundForAssociationCommand command, CancellationToken ct)
    {
        var account = await AssociationObligationRules.RequirePlatformAsync(actor, tenants, command.TenantId, ct);
        var reason = AssociationObligationRules.Reason(command.Request.Reason);
        var reference = command.Request.Reference?.Trim() ?? "";
        if (reference.Length is 0 or > ReferenceMaxLength || reference.Any(char.IsControl))
            throw new InputValidationException("EVENT_FEE_REFUND_REFERENCE_REQUIRED", "reference");
        var (e, registration) = await EventFeeRefundRules.PaidRegistrationAsync(events, registrations, command.TenantId, command.EventId, command.RegistrationId, ct);
        var payment = await refunds.RecordAsync(command.TenantId, registration.RegistrationId, account,
            new(command.Request.RefundedOn, $"{reference} (Quản trị viên nền tảng ghi nhận thay hiệp hội: {reason})"), ct);
        var amount = payment.PaidAmount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        outbox.Append(CommunityLifecycleMessages.RefundStatement(e, registration,
            $"Quản trị viên nền tảng đã ghi nhận thay hiệp hội việc hoàn {amount} đ cho bạn (chuyển khoản bên ngoài BizConnect) ngày {command.Request.RefundedOn:dd/MM/yyyy}, mã giao dịch {reference}.", clock.GetUtcNow()));
        await unit.SaveChangesAsync(ct);
        return payment;
    }
}
