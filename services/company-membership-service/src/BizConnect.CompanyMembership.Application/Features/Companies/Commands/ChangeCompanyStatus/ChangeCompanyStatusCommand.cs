using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;
public sealed record ChangeCompanyStatusCommand(Guid CompanyId, bool Restore, CompanyStatusInput Input) : ICommand<Company>;
