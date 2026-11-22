using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record AdminCompanyPage(IReadOnlyList<AdminCompanyItem> Items, int Page, int PageSize, int Total);
