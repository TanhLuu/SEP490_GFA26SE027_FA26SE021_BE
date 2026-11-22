using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>SA directory row of a company the platform has verified (its registration was approved).</summary>
public sealed record AdminCompanyItem(Guid CompanyId, string TaxId, string LegalName, string DisplayName, CompanyStatus Status, DateTimeOffset? VerifiedAt, DateTimeOffset CreatedAt, int ActiveMemberships);
