using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.UnitTests.Common;
/// <summary>Immutable scoped binaries with integrity checking. Cases use a valid one-pixel PNG fixture.</summary>
public sealed class FakeDocuments : IDocumentStorage
{
    public static readonly byte[] Png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC");
    public Dictionary<string,(string Kind,Guid Owner,byte[] Bytes,string Type)> Objects { get; } = [];
    public List<(string Kind,Guid Owner,string Key)> Reads { get; } = [];
    public List<string> Deleted { get; } = [];
    public int Puts { get; private set; }
    public Exception? Failure { get; set; }
    public Exception? ReadFailure { get; set; }
    public async Task<StoredDocument> PutAsync(string kind,Guid id,Stream content,string type,CancellationToken ct)
    {
        Puts++; if(Failure is not null) throw Failure;
        using var bytes=new MemoryStream(); await content.CopyToAsync(bytes,ct); var data=bytes.ToArray();
        Rules.Require(kind is "registration" or "verification" or "logo" && id!=Guid.Empty,400,"INVALID_DOCUMENT_SCOPE");
        Rules.Require(data.Length is >0 and <=10*1024*1024,413,"DOCUMENT_TOO_LARGE");
        var key=$"{kind}-{id:N}-{Guid.NewGuid():N}.bin";
        Objects.Add(key,(kind,id,data,type)); return new(key,type,Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant());
    }
    public Task<DocumentDownload> ReadAsync(string kind,Guid id,string key,string checksum,string name,CancellationToken ct)
    {
        Reads.Add((kind,id,key)); if(ReadFailure is not null) throw ReadFailure;
        if(!Objects.TryGetValue(key,out var file) || file.Kind!=kind || file.Owner!=id) throw new BusinessException(409,"DOCUMENT_BINARY_MISSING");
        Rules.Require(string.Equals(Convert.ToHexString(SHA256.HashData(file.Bytes)),checksum,StringComparison.OrdinalIgnoreCase),409,"DOCUMENT_CHECKSUM_MISMATCH");
        return Task.FromResult(new DocumentDownload(file.Bytes.ToArray(),file.Type,Path.GetFileName(name.Replace('\\','/'))));
    }
    public Task DeleteAsync(string kind,Guid id,string key,CancellationToken ct) { Deleted.Add(key); if(Objects.TryGetValue(key,out var row) && row.Kind==kind && row.Owner==id) Objects.Remove(key); return Task.CompletedTask; }
}
