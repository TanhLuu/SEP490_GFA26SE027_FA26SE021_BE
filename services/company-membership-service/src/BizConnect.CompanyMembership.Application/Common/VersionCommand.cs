using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public class VersionCommand
{
    [Required, Range(0, long.MaxValue)]
    public long? Version { get; init; }
}
