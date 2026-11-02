using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeValidateUpload;
public sealed class KnowledgeValidateUploadCommandHandler(ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries, IKnowledgeDocumentStore knowledgeStore, MediatR.ISender mediator) : AssociationKnowledgeContext(store, actor, client, options, clock, queries, knowledgeStore, mediator), IRequestHandler<KnowledgeValidateUploadCommand>
{
    public Task Handle(KnowledgeValidateUploadCommand request, CancellationToken ct)
    {
        var title = request.title;
        var filename = request.filename;
        var bytes = request.bytes;
        Rules.Require(!string.IsNullOrWhiteSpace(title) && title.Length <= 256, 400, "KNOWLEDGE_DOCUMENT_INVALID");
        Rules.Require(bytes > 0 && bytes <= options.MaxFileBytes, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        Rules.Require(filename.Length is> 0 and <= 255 && Path.GetFileName(filename) == filename && !filename.Contains('\\') && !filename.Any(char.IsControl) && options.AllowedFileTypes.Contains(Path.GetExtension(filename).ToLowerInvariant()), 415, "KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED");
        return Task.CompletedTask;
    }
}
