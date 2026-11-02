using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspendLoaded;
public sealed record CompanySuspendLoadedCommand(Company company, string reason) : IRequest;
