using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.ApplyUnappliedPayment;
/// <summary>Applies a retained package payment to its term once the association is open again.</summary>
public sealed record ApplyUnappliedPaymentCommand(Guid TenantId, Guid EventId) : IRequest<IReadOnlyList<UnappliedPayment>>;

public sealed class ApplyUnappliedPaymentCommandHandler(ITenantOperationsReader reader, IUnappliedPayments payments) : IRequestHandler<ApplyUnappliedPaymentCommand, IReadOnlyList<UnappliedPayment>>
{
    public async Task<IReadOnlyList<UnappliedPayment>> Handle(ApplyUnappliedPaymentCommand request, CancellationToken ct)
    {
        var tenant = await reader.TenantAsync(request.TenantId, ct) ?? throw new NotFoundException("Tenant was not found.");
        if (tenant.Status is TenantStatus.CLOSED or TenantStatus.CLOSING)
            throw new ConflictException("Hiệp hội đang đóng. Mở lại hiệp hội trước khi ghi khoản tiền vào gói, hoặc đánh dấu đã xử lý bên ngoài.", "TENANT_CLOSED");
        await payments.ApplyAsync(request.TenantId, request.EventId, ct);
        return await payments.ListAsync(request.TenantId, ct);
    }
}
