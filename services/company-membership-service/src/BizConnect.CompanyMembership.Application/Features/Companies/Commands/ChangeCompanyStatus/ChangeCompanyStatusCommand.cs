using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;
public sealed record ChangeCompanyStatusCommand(Guid CompanyId, bool Restore, CompanyStatusInput Input) : ICommand<CompanyView>;
