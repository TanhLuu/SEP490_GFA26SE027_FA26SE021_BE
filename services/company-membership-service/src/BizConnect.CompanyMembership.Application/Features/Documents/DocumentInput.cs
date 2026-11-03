using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed class DocumentInput : VersionCommand
{
    [Required, StringLength(80)]
    public string DocumentType { get; init; } = "";

    [Required, StringLength(255)]
    public string FileName { get; init; } = "";

    [Required, StringLength(500)]
    public string ObjectKey { get; init; } = "";

    [Required, StringLength(120)]
    public string ContentType { get; init; } = "";

    [Required, RegularExpression("^[a-fA-F0-9]{64}$")]
    public string ChecksumSha256 { get; init; } = "";
}
