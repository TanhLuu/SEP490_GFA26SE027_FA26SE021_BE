using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record OwnerProfile(Company Company, IReadOnlyList<IndustryView> Industries, Guid? RegistrationId = null);
