using System.ComponentModel.DataAnnotations;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.SettleUnappliedPayment;
/// <summary>Records that a retained package payment was settled outside the system.</summary>
public sealed record SettleUnappliedPaymentCommand(Guid TenantId, Guid EventId, SettlePaymentRequest Request) : IRequest<IReadOnlyList<UnappliedPayment>>;

public sealed class SettlePaymentRequest
{
    [Required, StringLength(500, MinimumLength = 5)]
    public string Note { get; init; } = "";
}

public sealed class SettleUnappliedPaymentCommandHandler(IUnappliedPayments payments, ICurrentAccount account, TimeProvider clock) : IRequestHandler<SettleUnappliedPaymentCommand, IReadOnlyList<UnappliedPayment>>
{
    public async Task<IReadOnlyList<UnappliedPayment>> Handle(SettleUnappliedPaymentCommand request, CancellationToken ct)
    {
        var actor = account.AccountId ?? throw new ForbiddenException("The authenticated principal has no valid account ID.");
        var note = request.Request.Note.Trim();
        if (note.Length is < 5 or > 500 || note.Any(char.IsControl))
            throw new ApplicationValidationException("Nhập ghi chú từ 5 đến 500 ký tự.", "SETTLEMENT_NOTE_INVALID");
        await payments.SettleAsync(request.TenantId, request.EventId, actor, note, clock.GetUtcNow(), ct);
        return await payments.ListAsync(request.TenantId, ct);
    }
}
