using MediatR;

namespace BizConnect.InsightsAudit.Application.Abstractions.Messaging;

public interface ICommand<out TResponse> : IRequest<TResponse>
{
}
