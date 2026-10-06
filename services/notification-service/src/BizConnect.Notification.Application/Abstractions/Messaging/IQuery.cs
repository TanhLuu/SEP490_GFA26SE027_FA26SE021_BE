using MediatR;

namespace BizConnect.Notification.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
