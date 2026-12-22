using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantLifecycle.Commands.ReconcilePayment;
/// <summary>The Super Admin records how a payment outside its invoice was settled. No money moves and the invoice keeps its status.</summary>
public sealed record ReconcilePaymentCommand(Guid TenantId, Guid PaymentIntentId, ReconcilePaymentRequest Request) : IRequest<IReadOnlyList<UnreconciledPayment>>;

public sealed class ReconcilePaymentCommandHandler(ITenantLifecycleStore store, IBillingActor actor, TimeProvider clock) : IRequestHandler<ReconcilePaymentCommand, IReadOnlyList<UnreconciledPayment>>
{
    public async Task<IReadOnlyList<UnreconciledPayment>> Handle(ReconcilePaymentCommand command, CancellationToken ct)
    {
        var platform = TenantLifecycleRules.RequirePlatform(actor, command.TenantId);
        var note = command.Request.Note?.Trim() ?? "";
        BillingActor.Require(note.Length is >= 5 and <= PaymentReconciliation.NoteMaxLength && !note.Any(char.IsControl), 400, "RECONCILIATION_NOTE_INVALID");
        var payment = await FindAsync(command, ct);
        BillingActor.Require(payment is not null, 404, "UNRECONCILED_PAYMENT_NOT_FOUND");
        await store.InInvoiceLockAsync(payment!.InvoiceId, async () =>
        {
            // Read again under the lock: another Super Admin may have just recorded it.
            var current = await FindAsync(command, ct);
            BillingActor.Require(current is not null, 409, "PAYMENT_ALREADY_RECONCILED");
            store.Add(new InvoiceStatusHistory
            {
                InvoiceStatusHistoryId = Guid.NewGuid(), InvoiceId = current!.InvoiceId, FromStatus = current.InvoiceStatus, ToStatus = current.InvoiceStatus,
                Reason = PaymentReconciliation.Reason(current.PaymentIntentId, note), ChangedByType = ActorType.ACCOUNT, ChangedById = platform.AccountId,
                ChangedAt = clock.GetUtcNow().ToUniversalTime()
            });
            await store.SaveAsync(ct);
            return true;
        }, ct);
        return await store.UnreconciledAsync(command.TenantId, ct);
    }

    private async Task<UnreconciledPayment?> FindAsync(ReconcilePaymentCommand command, CancellationToken ct) =>
        (await store.UnreconciledAsync(command.TenantId, ct)).SingleOrDefault(x => x.PaymentIntentId == command.PaymentIntentId);
}
