using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class ChangeRequestUpdateInput : ChangeRequestInput
{
    [Required, Range(0, long.MaxValue)]
    public long? Version { get; init; }
}
