using MediatR;

namespace BizConnect.CompanyMembership.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
