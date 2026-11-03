using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record PublicProfile(PublicCompany Company, IReadOnlyList<IndustryView> Industries);
