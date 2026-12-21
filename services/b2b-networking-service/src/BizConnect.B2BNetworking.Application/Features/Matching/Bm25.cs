namespace BizConnect.B2BNetworking.Application.Features.Matching;

/// <summary>Binary term frequency BM25 over distinct product terms. Repeating a word cannot boost rank.</summary>
internal sealed class Bm25
{
    private const double K1 = 1.2;
    private const double B = 0.75;
    private readonly Dictionary<string, double> _idf;
    private readonly double _total;
    private readonly double _averageLength;

    public Bm25(HashSet<string> query, IEnumerable<HashSet<string>> documents)
    {
        var counts = new Dictionary<string, int>();
        int size = 0, length = 0;
        foreach (var document in documents)
        {
            size++;
            length += document.Count;
            foreach (var term in document)
                if (query.Contains(term)) counts[term] = counts.GetValueOrDefault(term) + 1;
        }
        _averageLength = (double)length / Math.Max(1, size);
        _idf = query.ToDictionary(term => term, term => Math.Log((size + 1.0) / (counts.GetValueOrDefault(term) + 0.5)));
        _total = _idf.Values.Sum();
    }

    public double Relevance(HashSet<string> document)
    {
        if (_total == 0 || _averageLength == 0) return 0;
        var weight = 0.0;
        foreach (var (term, idf) in _idf)
            if (document.Contains(term)) weight += idf;
        // With tf = 1, normalize by the theoretical maximum at zero document length.
        var minimum = 1 + K1 * (1 - B);
        return weight / _total * minimum / (minimum + K1 * B * document.Count / _averageLength);
    }
}
