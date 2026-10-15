using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.CommunityEvent.API.Controllers;
using BizConnect.CommunityEvent.Application.Insights;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class EngagementSourceTests
{
    private static InsightsReadController Controller(Guid tenant,Func<object,object> reply,string? scope=null)
    {
        var sender=DispatchProxy.Create<ISender,SourceSender>();
        ((SourceSender)(object)sender).Reply=reply;
        return new(sender){ControllerContext=new(){HttpContext=new DefaultHttpContext{
            User=new ClaimsPrincipal(new ClaimsIdentity([new Claim("insights.read.tenant",scope??tenant.ToString("D"))]))}}};
    }

    [Theory]
    [InlineData("PLATFORM")]
    [InlineData("another-tenant")]
    public async Task Scoped_source_rejects_other_tenants_before_querying(string scope)
    {
        var tenant=Guid.NewGuid();var controller=Controller(tenant,_=>throw new Exception("Must not query"),scope);
        var end=DateTimeOffset.UtcNow;
        Assert.IsType<ForbidResult>(await controller.EngagementSignals(Guid.NewGuid(),tenant,end.AddDays(-30),end,default));
    }

    [Fact]
    public async Task Scoped_source_carries_resolved_membership_and_periods_to_receipt_query()
    {
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();var membership=Guid.NewGuid();var package=Guid.NewGuid();
        var end=DateTimeOffset.UtcNow;ReadEngagementSignals? request=null;
        var controller=Controller(tenant,r=>{
            request=Assert.IsType<ReadEngagementSignals>(r);
            return new EngagementSignals(tenant,company,request.Start,request.End,end,new Dictionary<string,decimal>(),membership);
        });
        var periods=new[]{new EngagementMembershipPeriod(end.AddDays(-2),end,package)};
        Assert.IsType<OkObjectResult>(await controller.EngagementSignals(company,tenant,end.AddDays(-30),end,default,membership,JsonSerializer.Serialize(periods,new JsonSerializerOptions(JsonSerializerDefaults.Web))));
        Assert.NotNull(request);Assert.Equal(membership,request.MembershipId);
        Assert.Equal(periods[0],Assert.Single(request.MembershipPeriods!));
    }

    [Fact]
    public async Task Scoped_source_rejects_empty_membership_context()
    {
        var tenant=Guid.NewGuid();var end=DateTimeOffset.UtcNow;
        var controller=Controller(tenant,_=>throw new Exception("Must not query"));
        Assert.IsType<BadRequestResult>(await controller.EngagementSignals(Guid.NewGuid(),tenant,end.AddDays(-30),end,default,Guid.Empty));
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData("unknown-field")]
    [InlineData("null-entry")]
    [InlineData("too-many")]
    [InlineData("outside-window")]
    [InlineData("offset")]
    [InlineData("empty-package")]
    [InlineData("oversized")]
    public async Task Source_rejects_untrusted_membership_periods(string kind)
    {
        var tenant=Guid.NewGuid();var end=DateTimeOffset.UtcNow;var start=end.AddDays(-30);
        var period=new EngagementMembershipPeriod(start,end,Guid.NewGuid());
        var periods=kind=="too-many"?Enumerable.Repeat(period,65).ToArray():new[]{period};
        if(kind=="outside-window")periods[0]=period with{Start=start.AddSeconds(-1)};
        if(kind=="offset")periods[0]=period with{Start=start.ToOffset(TimeSpan.FromHours(7))};
        if(kind=="empty-package")periods[0]=period with{PackageId=Guid.Empty};
        var json=JsonSerializer.Serialize(periods,new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if(kind=="malformed")json="{";
        if(kind=="unknown-field")json=json.Replace("{","{\"privateData\":true,");
        if(kind=="null-entry")json="[null]";
        if(kind=="oversized")json=new string(' ',16385);
        var controller=Controller(tenant,_=>throw new Exception("Must not query"));
        Assert.IsType<BadRequestResult>(await controller.EngagementSignals(Guid.NewGuid(),tenant,start,end,default,Guid.NewGuid(),json));
    }

    public class SourceSender:DispatchProxy
    {
        public Func<object,object> Reply {get;set;}=null!;
        protected override object? Invoke(MethodInfo? method,object?[]? args) =>
            typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(method!.ReturnType.GetGenericArguments()[0]).Invoke(null,[Reply(args![0]!)]);
    }
}
