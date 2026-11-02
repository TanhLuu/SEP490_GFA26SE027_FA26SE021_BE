using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;
public sealed record RequestVerificationInfoCommand(Guid CaseId, VerificationMoreInfoInput Input) : IRequest<VerificationCaseView>;
