namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;

public sealed record AiDocumentReadCoverage(int DocumentsSelected, int DocumentsRead, int ChunksRead,
    int? ChunksAvailable, int ReadCalls, bool Partial);

public sealed record AiReadingProgress(string Stage, int Completed, int Total);
public delegate Task AiReadingProgressSink(AiReadingProgress progress, CancellationToken ct);
