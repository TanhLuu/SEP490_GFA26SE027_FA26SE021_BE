using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteCompanyContact;

public sealed record DeleteCompanyContactCommand(Guid CompanyId, Guid ContactId, VersionCommand Input) : ICommand<bool>;
