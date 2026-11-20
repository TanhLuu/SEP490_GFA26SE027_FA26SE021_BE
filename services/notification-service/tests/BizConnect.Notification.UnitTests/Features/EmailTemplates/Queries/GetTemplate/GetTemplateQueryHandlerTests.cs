using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;
using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Queries.GetTemplate;

public sealed class GetTemplateQueryHandlerTests
{
    private readonly FakeEmailTemplateStore _store = new();

    [Fact]
    public async Task UnknownTemplateIsNotFound()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => new GetTemplateQueryHandler(_store).Handle(new GetTemplateQuery(Guid.NewGuid()), default));

        Assert.Equal((404, "EMAIL_TEMPLATE_NOT_FOUND"), (error.Status, error.Code));
    }
}
