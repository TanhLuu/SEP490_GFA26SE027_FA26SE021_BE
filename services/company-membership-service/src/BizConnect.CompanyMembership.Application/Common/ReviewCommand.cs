using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed class ReviewCommand : VersionCommand
{
    [StringLength(2000)]
    public string? Reason { get; init; }
}
