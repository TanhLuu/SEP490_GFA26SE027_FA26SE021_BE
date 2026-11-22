using BizConnect.CompanyMembership.Application.Features.Industries;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet;
public sealed record IndustryGetQuery(Guid id) : IRequest<IndustryCatalogView>;
