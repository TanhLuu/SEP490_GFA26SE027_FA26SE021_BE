using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateCompanySupportRequest;
public sealed record CreateCompanySupportRequestCommand(Guid companyId, CreateSupportRequest request) : IRequest<SupportRequestResponse>;
