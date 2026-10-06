using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteRepresentative;

public sealed record DeleteRepresentativeCommand(Guid CompanyId, Guid RepresentativeId, VersionCommand Input) : ICommand<bool>;
