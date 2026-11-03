using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.RegistrationAddDocument;
public sealed record RegistrationAddDocumentCommand(Guid id, DocumentInput input) : IRequest<BusinessRegistrationDocument>;
