using MediatR;


namespace BizConnect.PlatformTenant.Application.Abstractions.Messaging;
public interface ICommand<out TResponse> : IRequest<TResponse>
{
}
