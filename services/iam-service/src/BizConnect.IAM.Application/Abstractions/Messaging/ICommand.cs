using MediatR;

namespace BizConnect.IAM.Application.Abstractions.Messaging;

public interface ICommand<out TResponse> : IRequest<TResponse>
{
}
