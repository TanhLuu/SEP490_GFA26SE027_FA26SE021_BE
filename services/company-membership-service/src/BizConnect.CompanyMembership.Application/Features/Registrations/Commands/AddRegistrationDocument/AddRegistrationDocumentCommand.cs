using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.AddRegistrationDocument;

public sealed record AddRegistrationDocumentCommand(Guid RegistrationId, DocumentInput Input) : ICommand<BusinessRegistrationDocument>;
