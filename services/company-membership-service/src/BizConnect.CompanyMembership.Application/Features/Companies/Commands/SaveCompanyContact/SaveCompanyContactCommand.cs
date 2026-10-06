using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveCompanyContact;

public sealed record SaveCompanyContactCommand(Guid CompanyId, Guid? ContactId, ContactInput Input) : ICommand<CompanyContact>;
