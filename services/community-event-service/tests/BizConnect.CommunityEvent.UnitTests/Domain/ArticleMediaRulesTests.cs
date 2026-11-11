using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;

namespace BizConnect.CommunityEvent.UnitTests.Domain;

// FN-043-01 Compose, edit articles and attach files
public sealed class ArticleMediaRulesTests
{

    [Fact, UnitCase("FN-043-01", "UTCID03", "A", Pre = "Article draft with a file attachment", Input = "File storage reference '../contract.pdf'",
        Return = "Attachment not created", Exception = "ArgumentException (path traversal)")]
    public void FN043_01_UTCID03_RejectsTraversalStorageReference()
    {
        Assert.Throws<ArgumentException>(() => ArticleMediaRules.Create(Guid.NewGuid(), new(ArticleMediaType.FILE, "contract.pdf", "../contract.pdf")));
    }
}
