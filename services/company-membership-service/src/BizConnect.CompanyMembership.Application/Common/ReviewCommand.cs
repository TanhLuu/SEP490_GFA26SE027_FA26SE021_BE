using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed class ReviewCommand : VersionCommand
{
    [StringLength(2000)]
    public string? Reason { get; init; }
}
