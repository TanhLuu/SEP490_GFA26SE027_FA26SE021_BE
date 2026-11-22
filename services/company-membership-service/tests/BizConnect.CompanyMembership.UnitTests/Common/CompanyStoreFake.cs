using System.Linq.Expressions;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.UnitTests.Common;

/// <summary>Tracks reads and saved entity versions; serialized operations roll back all rows on failure.</summary>
public sealed class FakeCompanyStore : ICompanyDataStore, ICompanyQueryStore
{
    private List<object> _rows = [];
    private readonly Dictionary<object,string> _original = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _added = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _touched = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object,object> _detached = new(ReferenceEqualityComparer.Instance);
    public List<object> Added { get; } = [];
    public List<object> Removed { get; } = [];
    public List<Guid> Locks { get; } = [];
    public int Saves { get; private set; }
    public int Reads { get; private set; }
    public Exception? SaveFailure { get; set; }
    public Exception? ReadFailure { get; set; }
    public T Seed<T>(T row) where T:class { _rows.Add(row); _original[row]=Text(row); return row; }
    public IEnumerable<T> Rows<T>() where T:class => _rows.OfType<T>();
    private static string Text(object row) => JsonSerializer.Serialize(row,row.GetType());
    private static T Copy<T>(T row) where T:class
    {
        var copy=(T)JsonSerializer.Deserialize(Text(row),row.GetType())!;
        // These persisted values are hidden only from HTTP JSON; rollback must retain them.
        switch (row,copy)
        {
            case (AssociationKnowledgeDocument source,AssociationKnowledgeDocument target): target.OriginalFileContent=source.OriginalFileContent?.ToArray(); break;
            case (Company source,Company target): target.StatusChangedByAccountId=source.StatusChangedByAccountId; break;
            case (CompanyVerificationCase source,CompanyVerificationCase target): target.OpenedByAccountId=source.OpenedByAccountId; target.DecidedByAccountId=source.DecidedByAccountId; break;
            case (CompanyVerificationHistory source,CompanyVerificationHistory target): target.ChangedByAccountId=source.ChangedByAccountId; break;
        }
        return copy;
    }
    private T Detached<T>(T row) where T:class { var copy=Copy(row); _detached[copy]=row; return copy; }
    private void Read() { Reads++; if (ReadFailure is not null) throw ReadFailure; }
    public Task<T?> FindAsync<T>(Expression<Func<T,bool>> predicate,CancellationToken ct) where T:class { Read(); return Task.FromResult(Rows<T>().SingleOrDefault(predicate.Compile())); }
    public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T,bool>> predicate,CancellationToken ct) where T:class { Read(); return Task.FromResult<IReadOnlyList<T>>(Rows<T>().Where(predicate.Compile()).Select(Detached).ToArray()); }
    public Task<long> CountAsync<T>(Expression<Func<T,bool>> predicate,CancellationToken ct) where T:class { Read(); return Task.FromResult(Rows<T>().LongCount(predicate.Compile())); }
    public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T,bool>> predicate,Expression<Func<T,Guid>> order,int page,int size,CancellationToken ct) where T:class
    {
        Read(); Rules.Page(page,size); var key=order.Compile(); var rows=Rows<T>().Where(predicate.Compile()).OrderBy(x=>key(x).ToString("D"),StringComparer.Ordinal).ToArray();
        return Task.FromResult(new MembershipPage<T>(rows.Skip((page-1)*size).Take(size).Select(Detached).ToArray(),page,size,rows.Length));
    }
    public void Add<T>(T row) where T:class { _rows.Add(row); _added.Add(row); Added.Add(row); }
    public void Remove<T>(T row) where T:class { _rows.Remove(_detached.GetValueOrDefault(row,row)); Removed.Add(row); }
    public void Touch(IVersionedEntity row)
    {
        if (_detached.TryGetValue(row,out var tracked)) { var index=_rows.IndexOf(tracked); if(index>=0) _rows[index]=row; _original[row]=_original[tracked]; }
        _touched.Add(row);
    }
    public Task SaveAsync(CancellationToken ct)
    {
        if (SaveFailure is not null) throw SaveFailure;
        foreach (var row in _rows.OfType<IVersionedEntity>())
            if (!_added.Contains(row) && (_touched.Contains(row) || _original.TryGetValue(row,out var previous) && Text(row)!=previous)) row.Version=checked(row.Version+1);
        _added.Clear(); _touched.Clear(); _original.Clear(); foreach(var row in _rows) _original[row]=Text(row); Saves++; return Task.CompletedTask;
    }
    public Task<T> SerializedAsync<T>(Guid key,Func<Task<T>> operation,CancellationToken ct) { Locks.Add(key); return TransactionAsync(operation,ct); }
    public async Task<T> TransactionAsync<T>(Func<Task<T>> operation,CancellationToken ct)
    {
        var snapshot=_rows.Select(Copy).ToList(); var saves=Saves; var added=Added.Count; var removed=Removed.Count;
        try { return await operation(); }
        catch
        {
            _rows=snapshot; Saves=saves; Added.RemoveRange(added,Added.Count-added); Removed.RemoveRange(removed,Removed.Count-removed);
            _added.Clear(); _touched.Clear(); _detached.Clear(); _original.Clear(); foreach(var row in _rows) _original[row]=Text(row); throw;
        }
    }
}
