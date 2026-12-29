using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Tenancy;

/// <summary>A predicate narrows the read only when every row it accepts belongs to one company.</summary>
public sealed class CompanyTenantsTests
{
    private static readonly Guid Company = Guid.NewGuid();
    private sealed record Request(Guid CompanyId);

    [Fact]
    public void TheCompanyOfAConjunctionIsFound()
    {
        var local = Company;
        var request = new Request(Company);
        Assert.Equal(Company, Of<Membership>(x => x.CompanyId == local));
        Assert.Equal(Company, Of<Membership>(x => request.CompanyId == x.CompanyId && x.Status == MembershipStatus.ACTIVE));
        Assert.Equal(Company, Of<MembershipApplication>(x => x.Status == MembershipApplicationStatus.SUBMITTED && x.CompanyId == request.CompanyId));
        Assert.Equal(Company, Of<MembershipInvitation>(x => x.InvitationId != Guid.Empty && (x.CompanyId == local && x.TenantId != local)));
    }

    [Fact]
    public void OtherPredicatesReadEveryAssociation()
    {
        var local = Company;
        Guid[] several = [Company, Guid.NewGuid()];
        Assert.Null(Of<Membership>(x => x.CompanyId == local || x.TenantId == local));
        Assert.Null(Of<Membership>(x => !(x.CompanyId == local)));
        Assert.Null(Of<Membership>(x => x.CompanyId != local));
        Assert.Null(Of<Membership>(x => several.Contains(x.CompanyId)));
        Assert.Null(Of<Membership>(x => x.MembershipId == local));
        Assert.Null(Of<Membership>(x => x.CompanyId == x.TenantId));
        Assert.Null(Of<Company>(x => x.CompanyId == local));
    }

    private static Guid? Of<T>(Expression<Func<T, bool>> predicate) => CompanyTenants.CompanyOf(predicate);
}
