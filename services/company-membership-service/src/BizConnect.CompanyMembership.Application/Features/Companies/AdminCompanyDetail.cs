using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>SA view of one verified company: full profile, the approved registration (documents) and every association membership.</summary>
public sealed record AdminCompanyDetail(OwnerProfile Profile, Guid? RegistrationId, IReadOnlyList<AdminCompanyMembership> Memberships, Guid? StatusChangedByAccountId = null);
