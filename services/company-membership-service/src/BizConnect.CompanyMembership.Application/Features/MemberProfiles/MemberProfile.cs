using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed record MemberProfile(MemberCompany Company, IReadOnlyList<MemberAccount> Accounts, ApprovedBusinessRegistration? Registration);
