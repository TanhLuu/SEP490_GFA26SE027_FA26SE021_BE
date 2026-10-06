using MediatR;

namespace BizConnect.BillingPayment.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse> { }
