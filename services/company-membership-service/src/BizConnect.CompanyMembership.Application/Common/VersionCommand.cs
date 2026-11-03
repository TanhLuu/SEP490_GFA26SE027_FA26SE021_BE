using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public class VersionCommand
{
    [Required, Range(0, long.MaxValue)]
    public long? Version { get; init; }
}
