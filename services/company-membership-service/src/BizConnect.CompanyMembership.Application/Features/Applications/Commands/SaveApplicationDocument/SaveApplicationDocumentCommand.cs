using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SaveApplicationDocument;

public sealed record SaveApplicationDocumentCommand(Guid ApplicationId, Guid? DocumentId, ApplicationDocumentInput Input) : ICommand<MembershipApplicationDocument>;
