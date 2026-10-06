using MediatR;

namespace BizConnect.PlatformTenant.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse> { }
