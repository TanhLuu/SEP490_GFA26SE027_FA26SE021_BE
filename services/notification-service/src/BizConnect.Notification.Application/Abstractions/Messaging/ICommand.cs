using MediatR;

namespace BizConnect.Notification.Application.Abstractions.Messaging;

public interface ICommand<out TResponse> : IRequest<TResponse>
{
}
