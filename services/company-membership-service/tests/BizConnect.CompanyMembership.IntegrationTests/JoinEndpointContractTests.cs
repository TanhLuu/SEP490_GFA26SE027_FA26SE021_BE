using System.Reflection;
using BizConnect.CompanyMembership.API.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

// Controller metadata only. Never starts a host or a PostgreSQL fixture.
public sealed class JoinEndpointContractTests
{
    [Fact]
    public void JoiningHasNoSecondDossierWritersAndScopedApprovedDownloadsRemain()
    {
        var owner = Actions(typeof(MembershipApplicationsController));
        Assert.DoesNotContain(owner, x => x.Method == "PUT");
        Assert.DoesNotContain(owner, x => x.Method == "POST" && x.Template != "submit");
        Assert.DoesNotContain(owner, x => x.Template is "requirements" or "documents" or "information-requests");
        var association = Actions(typeof(AssociationMembershipApplicationsController));
        Assert.DoesNotContain(association, x => x.Template?.Contains("request-more-info", StringComparison.Ordinal) == true);
        Assert.Contains(association, x => x.Method == "POST" && x.Template == "{applicationId:guid}/approve");
        Assert.Contains(association, x => x.Method == "POST" && x.Template == "{applicationId:guid}/reject");
        Assert.Null(typeof(MembershipPackagesController).Assembly.GetType("BizConnect.CompanyMembership.API.Controllers.MembershipRequirementsController"));
        var documents = Actions(typeof(DocumentFilesController));
        Assert.DoesNotContain(documents, x => x.Method != "GET" && x.Template?.Contains("membership-applications", StringComparison.Ordinal) == true);
        Assert.Equal(2, documents.Count(x => x.Method == "GET" && x.Template?.Contains("approved-business-documents", StringComparison.Ordinal) == true));
        Assert.DoesNotContain(documents, x => x.Template?.Contains("membership-applications", StringComparison.Ordinal) == true &&
            x.Template.Contains("/documents/", StringComparison.Ordinal));
        Assert.DoesNotContain(Actions(typeof(MembershipsController)), x => x.Template?.EndsWith("billing-invoice/retry", StringComparison.Ordinal) == true);
        Assert.Contains(documents, x => x.Method == "POST" && x.Template == "api/business-registrations/{id:guid}/documents/upload");
    }
    private static (string Method, string? Template)[] Actions(Type type) => type.GetMethods()
        .SelectMany(x => x.GetCustomAttributes<HttpMethodAttribute>()).SelectMany(x => x.HttpMethods.Select(method => (method, x.Template))).ToArray();
}
