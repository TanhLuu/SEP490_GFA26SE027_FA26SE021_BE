using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveRepresentative;

public sealed record SaveRepresentativeCommand(Guid CompanyId, Guid? RepresentativeId, RepresentativeInput Input) : ICommand<CompanyRepresentative>;
