using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Queries.GetTemplates;

public sealed class GetTemplatesQueryHandlerTests
{
    private readonly FakeEmailTemplateStore _store = new();

    [Fact]
    public async Task ListsTemplatesWithTheirVersions()
    {
        var reset = TestData.Template();
        var verify = TestData.Template("EMAIL_VERIFICATION_EMAIL");
        _store.Templates.AddRange([reset, verify]);
        _store.AddVersion(TestData.Version(reset, 1, active: true));
        _store.AddVersion(TestData.Version(reset, 2));

        var templates = await new GetTemplatesQueryHandler(_store).Handle(new GetTemplatesQuery(), default);

        Assert.Equal(2, templates.Length);
        Assert.Equal(2, templates.Single(t => t.NotificationTemplateId == reset.NotificationTemplateId).Versions.Length);
        Assert.Empty(templates.Single(t => t.NotificationTemplateId == verify.NotificationTemplateId).Versions);
    }

    [Fact]
    public async Task NoTemplateGivesEmptyList() => Assert.Empty(await new GetTemplatesQueryHandler(_store).Handle(new GetTemplatesQuery(), default));
}
