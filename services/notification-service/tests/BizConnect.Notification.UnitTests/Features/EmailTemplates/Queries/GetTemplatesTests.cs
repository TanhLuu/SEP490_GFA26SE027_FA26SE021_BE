using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;
using BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Queries;

// FN-057-01 View templates and create email versions
public sealed class GetTemplatesTests
{
    private readonly FakeEmailTemplateStore _store = new();

    [Fact, UnitCase("FN-057-01", "UTCID02", "A", Pre = "None", Input = "unknown template id", Return = "Not found",
        Exception = "AdminFault 404 EMAIL_TEMPLATE_NOT_FOUND")]
    public async Task FN057_01_UTCID02_UnknownTemplateIsNotFound()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => new GetTemplateQueryHandler(_store).Handle(new GetTemplateQuery(Guid.NewGuid()), default));

        Assert.Equal((404, "EMAIL_TEMPLATE_NOT_FOUND"), (error.Status, error.Code));
    }
}
