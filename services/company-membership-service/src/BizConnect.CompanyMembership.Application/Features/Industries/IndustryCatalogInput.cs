using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class IndustryCatalogInput
{
    [Required, StringLength(80)]
    public string Code { get; init; } = "";

    [Required, StringLength(200)]
    public string Name { get; init; } = "";

    [Required]
    public ActiveStatus? Status { get; init; }
}
