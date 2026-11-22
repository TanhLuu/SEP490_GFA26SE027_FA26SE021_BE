using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;
public sealed record DispatchCompanyOwnerOutboxCommand : IRequest<bool>;
