using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public sealed record ReviewCompany(Guid CompanyId, string TaxId, string LegalName, string DisplayName, CompanyStatus Status, DateOnly? FoundedDate, string? Description, string? Email, string? Phone, string? Address);
