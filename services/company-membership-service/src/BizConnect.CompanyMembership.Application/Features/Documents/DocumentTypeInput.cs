using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class DocumentTypeInput
{
    [Required, StringLength(200)]
    public string Name { get; init; } = "";

    [StringLength(500)]
    public string? Description { get; init; }

    [Required]
    public ActiveStatus? Status { get; init; }
    public bool? IsRequired { get; init; }
    public bool? ForBusiness { get; init; }
    public bool? ForAssociation { get; init; }
    public bool? RequiredForAssociation { get; init; }

    [Range(0, long.MaxValue)]
    public long? Version { get; init; }
}
