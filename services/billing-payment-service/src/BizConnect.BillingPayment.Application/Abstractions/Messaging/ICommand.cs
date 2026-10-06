using MediatR;

namespace BizConnect.BillingPayment.Application.Abstractions.Messaging;

public interface ICommand<out TResponse> : IRequest<TResponse> { }
