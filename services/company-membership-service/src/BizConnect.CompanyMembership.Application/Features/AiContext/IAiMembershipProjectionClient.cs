using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiContext;
public interface IAiMembershipProjectionClient
{
    Task SendAsync(AiMembershipSnapshot snapshot, CancellationToken ct);
}
