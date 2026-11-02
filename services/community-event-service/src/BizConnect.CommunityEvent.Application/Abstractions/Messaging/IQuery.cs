using MediatR;

namespace BizConnect.CommunityEvent.Application.Abstractions.Messaging;
public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
