using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeKnowledge(FakeCompanyStore store) : IAiKnowledgeClient, IKnowledgeDocumentStore
{
    public int PreviewCalls { get; private set; }
    public Action? BeforePreviewReturn { get; set; }
    public KnowledgeIngestResult Result { get; set; } = new(20,1,"txt");
    public Exception? Failure { get; set; }
    public Exception? UploadFailure { get; set; }
    public List<(Guid Tenant,Guid Document,int Version,byte[] Bytes)> Uploads { get; } = [];
    public List<(Guid Tenant,Guid Document,int Version,bool Active)> Activations { get; } = [];
    public List<(Guid Tenant,Guid Document)> Purges { get; } = [];
    public async Task<KnowledgeIngestResult> UploadAsync(Guid tenant,Guid document,int version,string title,string filename,string type,Stream stream,CancellationToken ct)
    {
        using var copy=new MemoryStream(); await stream.CopyToAsync(copy,ct); Uploads.Add((tenant,document,version,copy.ToArray())); if((UploadFailure ?? Failure) is { } failure) throw failure; return Result;
    }
    public Task SetActiveAsync(Guid tenant,Guid document,int version,bool active,CancellationToken ct) { Activations.Add((tenant,document,version,active)); if(Failure is not null) throw Failure; return Task.CompletedTask; }
    public Task PurgeAsync(Guid tenant,Guid document,CancellationToken ct) { Purges.Add((tenant,document)); if(Failure is not null) throw Failure; return Task.CompletedTask; }
    public Task<string> PreviewAsync(Guid tenant,Guid document,int version,string title,string filename,Stream stream,CancellationToken ct)
    {
        PreviewCalls++; BeforePreviewReturn?.Invoke(); if(Failure is not null) throw Failure; return Task.FromResult("Read-only document content.");
    }
    public Task<IReadOnlyList<KnowledgeDocumentView>> KnowledgeDocumentsAsync(Guid tenant,CancellationToken ct) => Task.FromResult<IReadOnlyList<KnowledgeDocumentView>>(store.Rows<AssociationKnowledgeDocument>().Where(d=>d.TenantId==tenant).Select(KnowledgeDocumentView.From).ToArray());
}
