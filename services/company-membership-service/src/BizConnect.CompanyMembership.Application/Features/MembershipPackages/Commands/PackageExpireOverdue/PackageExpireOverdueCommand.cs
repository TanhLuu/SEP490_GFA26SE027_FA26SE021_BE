using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;
public sealed record PackageExpireOverdueCommand(Guid subscriptionId) : IRequest<bool>;
