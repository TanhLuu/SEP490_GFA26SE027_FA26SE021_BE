using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record AssociationKnowledgeOptions(long MaxFileBytes, int MaxDocumentsPerTenant, IReadOnlyList<string> AllowedFileTypes, long RequestOverheadBytes, TimeSpan ProcessingLease, int MaxPages, int CharactersPerPage = 3000) : IAssociationKnowledgeOptions;
public interface IAssociationKnowledgeOptions
{
    long MaxFileBytes { get; }

    int MaxDocumentsPerTenant { get; }

    IReadOnlyList<string> AllowedFileTypes { get; }

    long RequestOverheadBytes { get; }

    TimeSpan ProcessingLease { get; }

    int MaxPages { get; }

    int CharactersPerPage { get; }
}
