using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DeleteRegistrationDocument;
public sealed record DeleteRegistrationDocumentCommand(Guid Id, Guid DocumentId, VersionCommand Input) : IRequest;
