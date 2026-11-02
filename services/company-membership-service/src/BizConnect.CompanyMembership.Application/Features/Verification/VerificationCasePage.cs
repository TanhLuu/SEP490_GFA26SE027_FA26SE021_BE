using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationCasePage(IReadOnlyList<VerificationCaseItem> Items, int Page, int PageSize, int Total);
