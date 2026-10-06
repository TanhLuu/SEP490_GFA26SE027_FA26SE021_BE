using MediatR;

namespace BizConnect.CompanyMembership.Application.Abstractions.Messaging;

public interface ICommand<out TResponse> : IRequest<TResponse>
{
}
