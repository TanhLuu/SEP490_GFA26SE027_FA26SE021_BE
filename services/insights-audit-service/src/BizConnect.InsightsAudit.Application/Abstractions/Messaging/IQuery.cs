using MediatR;

namespace BizConnect.InsightsAudit.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse>
{
}
