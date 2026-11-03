using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiContext;
public sealed record AiContextSyncResult(int Sent, int? NextPage);
