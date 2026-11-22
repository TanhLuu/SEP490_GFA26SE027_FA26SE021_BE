using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed class ChangeRequestUpdateInput : ChangeRequestInput
{
    [Required, Range(0, long.MaxValue)]
    public long? Version { get; init; }
}
