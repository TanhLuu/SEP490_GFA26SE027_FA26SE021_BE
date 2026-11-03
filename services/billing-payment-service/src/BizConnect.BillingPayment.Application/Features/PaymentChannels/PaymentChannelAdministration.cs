using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels;
public interface IPaymentChannelAdministrationStore
{
    Task<IReadOnlyList<PaymentChannel>> ListAsync(CancellationToken ct);
    Task<T> InGlobalTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}
