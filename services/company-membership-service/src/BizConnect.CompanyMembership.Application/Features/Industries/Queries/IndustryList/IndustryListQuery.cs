using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
public sealed record IndustryListQuery(string? search, ActiveStatus? status, int page, int pageSize) : IRequest<MembershipPage<IndustryCatalogView>>;
