using MediatR;

namespace BizConnect.IAM.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
