using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed record MemberProfile(MemberCompany Company, IReadOnlyList<MemberAccount> Accounts, ApprovedBusinessRegistration? Registration);
