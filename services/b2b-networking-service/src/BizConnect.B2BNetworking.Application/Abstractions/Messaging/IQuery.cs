using MediatR;

namespace BizConnect.B2BNetworking.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
