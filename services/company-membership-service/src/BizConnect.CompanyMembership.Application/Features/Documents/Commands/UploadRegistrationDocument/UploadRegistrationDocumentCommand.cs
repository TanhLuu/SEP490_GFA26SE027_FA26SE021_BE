using BizConnect.CompanyMembership.Application.Features.Registrations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.UploadRegistrationDocument;
public sealed record UploadRegistrationDocumentCommand(Guid Id, long? Version, string Type, string Name, string ContentType, Stream Content) : IRequest<BusinessRegistrationDocumentView>;
