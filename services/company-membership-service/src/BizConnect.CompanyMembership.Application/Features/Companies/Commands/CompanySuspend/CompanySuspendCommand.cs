using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspend;
public sealed record CompanySuspendCommand(Guid companyId, CompanyStatusInput input) : IRequest<Company>;
