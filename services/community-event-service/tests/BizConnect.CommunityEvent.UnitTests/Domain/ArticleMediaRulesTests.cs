using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-043-01 Compose news and attach media
public sealed class ArticleMediaRulesTests
{

    [Fact, UnitCase("FN-043-01", "UTCID01", "N", Pre = "Valid stored state", Input = "ArticleMediaRules: accepts Opaque Storage Reference",
        Return = "Accepts Opaque Storage Reference", Exception = "None")]
    public void FN043_01_UTCID01_AcceptsOpaqueStorageReference()
    {
        var id = Guid.NewGuid();
        var media = ArticleMediaRules.Create(id, new(ArticleMediaType.FILE, "contract.pdf", "documents/contract.pdf"));

        Assert.Equal(id, media.ArticleId);
        Assert.Equal("documents/contract.pdf", media.ObjectKey);
    }

    [Fact, UnitCase("FN-043-01", "UTCID02", "A", Pre = "Valid stored state", Input = "ArticleMediaRules: rejects Traversal Storage Reference",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
    public void FN043_01_UTCID02_RejectsTraversalStorageReference()
    {
        Assert.Throws<ArgumentException>(() => ArticleMediaRules.Create(Guid.NewGuid(), new(ArticleMediaType.FILE, "contract.pdf", "../contract.pdf")));
    }
}
