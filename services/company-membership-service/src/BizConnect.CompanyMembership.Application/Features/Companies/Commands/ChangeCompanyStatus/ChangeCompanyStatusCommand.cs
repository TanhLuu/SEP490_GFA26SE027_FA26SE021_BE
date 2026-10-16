using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;

public sealed record ChangeCompanyStatusCommand(Guid CompanyId, bool Restore, CompanyStatusInput Input) : ICommand<Company>;
