using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests;

// FN-018-02 View requests and start handling
public sealed class SupportFilesTests
{
    [Fact, UnitCase("FN-018-02", "UTCID03", "B", Pre = "Valid stored state", Input = "Four multipart images; maximum three",
        Return = "Batch rejected", Exception = "ApplicationValidationException")]
    public void FN018_02_UTCID03_RejectsFourthMultipartImage()
    {
        var file = new SupportAttachmentFile("proof.jpg", "image/jpeg", TestData.SupportImage);

        Assert.Throws<ApplicationValidationException>(() => SupportFiles.NormalizeMany([file, file, file, file]));
    }
}
