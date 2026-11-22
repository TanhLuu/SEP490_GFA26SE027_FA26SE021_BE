using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public sealed record MembershipApplicationView(MembershipApplication Application, ReviewCompany Company, ApprovedBusinessRegistration? ApprovedBusinessRegistration = null);
