using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.DeleteVerificationDocument;
public sealed record DeleteVerificationDocumentCommand(Guid CompanyId, Guid CaseId, Guid DocumentId, VersionCommand Input) : IRequest;
