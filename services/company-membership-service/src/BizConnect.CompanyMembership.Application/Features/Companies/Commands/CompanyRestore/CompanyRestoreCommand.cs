using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestore;
public sealed record CompanyRestoreCommand(Guid companyId, CompanyStatusInput input) : IRequest<Company>;
