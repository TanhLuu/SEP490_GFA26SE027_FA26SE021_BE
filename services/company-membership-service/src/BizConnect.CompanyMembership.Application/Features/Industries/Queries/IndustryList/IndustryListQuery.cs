using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
public sealed record IndustryListQuery(string? search, ActiveStatus? status, int page, int pageSize) : IRequest<MembershipPage<Industry>>;
