using System.Reflection;
using System.Security.Claims;
using BizConnect.IAM.API.Controllers;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Integration;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authorization;

// Controller boundary only: no startup, production handlers or database connection.
public sealed class CompanyRepresentativeContractTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrForeignSignedCompanyIsRejectedBeforeDispatch(bool foreign)
    {
        var mediator = DispatchProxy.Create<IMediator, Recorder>();
        var recording = (Recorder)mediator;
        var controller = Controller(mediator, foreign ? Guid.NewGuid() : null);
        Assert.Equal("SERVICE_COMPANY_SCOPE_MISMATCH", (await Assert.ThrowsAsync<IamException>(() =>
            controller.Representative(Guid.NewGuid(), default))).Code);
        Assert.Null(recording.Request);
    }
    [Fact]
    public async Task SignedCompanyScopeReachesOnlyNameQuery()
    {
        var id = Guid.NewGuid(); var mediator = DispatchProxy.Create<IMediator, Recorder>();
        var result = await Controller(mediator, id).Representative(id, default);
        Assert.Equal(id, Assert.IsType<CompanyRepresentativeQuery>(((Recorder)mediator).Request).CompanyId);
        Assert.Equal("Representative", result.DisplayName);
    }
    private static CompanyOwnerAccessController Controller(IMediator mediator, Guid? companyId)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(companyId.HasValue ?
            new[] { new Claim("company_id", companyId.Value.ToString()) } : Array.Empty<Claim>(), "CompanyService"));
        return new(null!, mediator) { ControllerContext = new ControllerContext { HttpContext = context } };
    }
    public class Recorder : DispatchProxy
    {
        public object? Request;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name != "Send") throw new NotSupportedException();
            Request = args![0];
            return Task.FromResult(new CompanyRepresentativeName("Representative"));
        }
    }
}
