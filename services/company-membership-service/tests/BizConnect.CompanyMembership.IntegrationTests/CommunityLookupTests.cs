using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Features.Community.Queries;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class CommunityLookupTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task PrivateLookup_ValidatesTenantStatusUnknownTargets_AndFrozenMembershipIdentity()
    {
        await using var database=await fixture.CreateDatabaseAsync();using var signer=new CommunityTestSigner();
        await using var api=new BusinessApi(database,settings:signer.Settings);
        var tenant=Guid.NewGuid();var foreign=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        await using var db=database.OpenContext();
        MembershipTier Tier(Guid t,ActiveStatus status)=>new(){TierId=Guid.NewGuid(),TenantId=t,Code=Guid.NewGuid().ToString("N"),Name="Tier",Status=status,CreatedAt=now,UpdatedAt=now};
        var tier=Tier(tenant,ActiveStatus.ACTIVE);var other=Tier(foreign,ActiveStatus.ACTIVE);var inactive=Tier(tenant,ActiveStatus.INACTIVE);
        var type=new OrganizationUnitType{UnitTypeId=Guid.NewGuid(),TenantId=tenant,Code="GROUP",Name="Group",Status=ActiveStatus.ACTIVE};
        OrganizationUnit Unit(Guid t,OrganizationUnitStatus status)=>new(){OrganizationUnitId=Guid.NewGuid(),TenantId=t,UnitTypeId=type.UnitTypeId,Name="Unit",Status=status,CreatedAt=now};
        var unit=Unit(tenant,OrganizationUnitStatus.ACTIVE);var otherUnit=Unit(foreign,OrganizationUnitStatus.ACTIVE);var closed=Unit(tenant,OrganizationUnitStatus.INACTIVE);
        var company=new Company{CompanyId=Guid.NewGuid(),TaxId="C_"+Guid.NewGuid().ToString("N"),LegalName="Company",DisplayName="Company",Status=CompanyStatus.ACTIVE,CreatedAt=now,UpdatedAt=now};
        var member=new Membership{MembershipId=Guid.NewGuid(),TenantId=tenant,CompanyId=company.CompanyId,TierId=tier.TierId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.ACTIVE,StartsAt=now,ActivatedAt=now,CreatedAt=now,UpdatedAt=now};
        db.AddRange(tier,other,inactive,type,unit,otherUnit,closed,company,member,new OrganizationUnitMembership{OrganizationUnitId=unit.OrganizationUnitId,MembershipId=member.MembershipId,JoinedAt=now,Status=OrganizationUnitMembershipStatus.ACTIVE});
        await db.SaveChangesAsync();
        api.Client.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(tenant,"company-membership-service"));
        var route=$"/api/internal/community/tenants/{tenant}";
        TypedTarget[] targets=[new("MEMBERSHIP_TIER",tier.TierId),new("MEMBERSHIP_TIER",other.TierId),new("MEMBERSHIP_TIER",inactive.TierId),new("MEMBERSHIP_TIER",Guid.NewGuid()),new("ORGANIZATION_UNIT",unit.OrganizationUnitId),new("ORGANIZATION_UNIT",otherUnit.OrganizationUnitId),new("ORGANIZATION_UNIT",closed.OrganizationUnitId),new("ORGANIZATION_UNIT",Guid.NewGuid()),new("COMPANY",company.CompanyId)];
        var response=await api.Client.PostAsJsonAsync(route+"/targets/validate",targets);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var result=(await response.Content.ReadFromJsonAsync<TargetValidationResult>())!;
        Assert.Equal(new[]{true,false,false,false,true,false,false,false,true},result.Targets.Select(x=>x.IsValid));
        var ctx=(await api.Client.GetFromJsonAsync<MembershipContext>(route+$"/companies/{company.CompanyId}/membership-context"))!;
        Assert.True(ctx.ActiveMembership);Assert.Equal(new[]{unit.OrganizationUnitId},ctx.OrganizationUnitIds);
        async Task<EligibilityResult> Eligible(Guid selectedUnit)
        { var r=await api.Client.PostAsJsonAsync(route+"/voting-eligibility",new EligibilityInput([tier.TierId],[selectedUnit]));Assert.Equal(HttpStatusCode.OK,r.StatusCode);return (await r.Content.ReadFromJsonAsync<EligibilityResult>())!; }
        var snapshot=await Eligible(unit.OrganizationUnitId);Assert.True(snapshot.CriteriaValid);Assert.Equal(new[]{member.MembershipId},snapshot.MembershipIds);
        var rejected=await Eligible(otherUnit.OrganizationUnitId);Assert.False(rejected.CriteriaValid);Assert.Empty(rejected.MembershipIds);
        member.Status=MembershipStatus.SUSPENDED;await db.SaveChangesAsync();
        ctx=(await api.Client.GetFromJsonAsync<MembershipContext>(route+$"/companies/{company.CompanyId}/membership-context"))!;
        Assert.False(ctx.ActiveMembership);Assert.Equal(member.MembershipId,ctx.MembershipId);Assert.Empty(ctx.OrganizationUnitIds);
        Assert.Empty((await Eligible(unit.OrganizationUnitId)).MembershipIds);Assert.Single(snapshot.MembershipIds);
        Assert.False(db.Database.HasPendingModelChanges());
    }
    [Fact]
    public async Task PrivateLookup_DoesNotAcceptUserTokenOrForeignTenantAndSpoofedHeaders()
    {
        await using var database=await fixture.CreateDatabaseAsync();using var signer=new CommunityTestSigner();await using var api=new BusinessApi(database,settings:signer.Settings);
        var tenant=Guid.NewGuid();var route=$"/api/internal/community/tenants/{tenant}/targets/validate";
        api.Client.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");api.Client.DefaultRequestHeaders.Add("X-Tenant",tenant.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized,(await api.Client.PostAsJsonAsync(route,new[]{new TypedTarget("MEMBERSHIP_TIER",Guid.NewGuid())})).StatusCode);
        api.Client.DefaultRequestHeaders.Authorization=new("Bearer",api.Iam.Add(Guid.NewGuid(),role:"SUPER_ADMIN"));
        Assert.Equal(HttpStatusCode.Unauthorized,(await api.Client.PostAsJsonAsync(route,new[]{new TypedTarget("MEMBERSHIP_TIER",Guid.NewGuid())})).StatusCode);
        api.Client.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(Guid.NewGuid(),"company-membership-service"));
        Assert.Equal(HttpStatusCode.Forbidden,(await api.Client.PostAsJsonAsync(route,new[]{new TypedTarget("MEMBERSHIP_TIER",Guid.NewGuid())})).StatusCode);
    }
}
