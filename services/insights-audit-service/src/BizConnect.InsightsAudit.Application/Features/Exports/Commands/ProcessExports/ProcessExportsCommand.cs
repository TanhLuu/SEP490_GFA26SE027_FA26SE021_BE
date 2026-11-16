using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.ProcessExports;

public sealed record ProcessExportsCommand : IRequest<int>;
