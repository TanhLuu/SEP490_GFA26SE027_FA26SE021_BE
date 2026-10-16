using System.Linq.Expressions;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class MembershipDisplayTests
{
    [Fact]
    public async Task Authorized_page_adds_names_without_returning_unrelated_companies_or_dropping_ids()
    {
        var company = new Company { CompanyId = Guid.NewGuid(), DisplayName = "Minh Phat", LegalName = "Minh Phat LLC" };
        var unrelated = new Company { CompanyId = Guid.NewGuid(), DisplayName = "Private other company" };
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), Name = "Annual partner", Status = ActiveStatus.INACTIVE };
        var member = new Membership { MembershipId = Guid.NewGuid(), CompanyId = company.CompanyId, PackageId = package.PackageId, TenantId = Guid.NewGuid(), Version = 9 };
        var store = new NameStore(); store.Rows.AddRange([company, unrelated, package]);
        var result = await new MembershipDisplayReader(store).MembersAsync(new([member, member], 2, 20, 42), default);
        Assert.Equal(2, result.Page); Assert.Equal(42, result.Total);
        Assert.Equal(2, store.Queries.Count); // batch queries, not one query per row
        var first = result.Items[0]; Assert.Equal("Minh Phat", first.CompanyName); Assert.Equal("Annual partner", first.PackageName);
        var json = JsonSerializer.SerializeToElement(first, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(member.MembershipId, json.GetProperty("membershipId").GetGuid());
        Assert.Equal(member.TenantId, json.GetProperty("tenantId").GetGuid());
        Assert.Equal(9, json.GetProperty("version").GetInt64());
        Assert.False(json.TryGetProperty("record", out _));
        Assert.DoesNotContain("Private other company", json.ToString());
    }
    [Fact]
    public async Task Missing_deleted_reference_does_not_become_a_fake_name_or_hide_the_membership()
    {
        var member = new Membership { MembershipId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), PackageId = Guid.NewGuid() };
        var result = await new MembershipDisplayReader(new NameStore()).MemberAsync(member, default);
        Assert.Null(result.CompanyName); Assert.Null(result.PackageName); Assert.Equal(member.MembershipId, result.MembershipId);
    }
    [Fact]
    public async Task Application_uses_legal_name_when_display_name_is_empty()
    {
        var company = new Company { CompanyId = Guid.NewGuid(), LegalName = "Legal identity" };
        var store = new NameStore(); store.Rows.Add(company);
        var application = new MembershipApplication { CompanyId = company.CompanyId, ApplicationId = Guid.NewGuid() };
        var result = await new MembershipDisplayReader(store).ApplicationsAsync(new([application], 1, 20, 1), default);
        Assert.Equal("Legal identity", result.Items[0].CompanyName); Assert.Single(store.Queries);
    }
    [Fact]
    public async Task Invitation_keeps_envelope_and_effective_status_and_adds_package_name()
    {
        var company = new Company { CompanyId = Guid.NewGuid(), DisplayName = "An Viet" };
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), Name = "Partner" };
        var invitation = new MembershipInvitation { CompanyId = company.CompanyId, ProposedPackageId = package.PackageId };
        var store = new NameStore(); store.Rows.AddRange([company, package]);
        var result = (await new MembershipDisplayReader(store).InvitationsAsync(new([new(invitation, MembershipInvitationStatus.EXPIRED)], 1, 20, 1), default)).Items[0];
        Assert.Same(invitation, result.Invitation); Assert.Equal(MembershipInvitationStatus.EXPIRED, result.EffectiveStatus);
        Assert.Equal("An Viet", result.CompanyName); Assert.Equal("Partner", result.ProposedPackageName);
    }
    private sealed class NameStore : ICompanyStore
    {
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => throw new NotImplementedException();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct) => throw new NotImplementedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => throw new NotImplementedException();
        public readonly List<object> Rows = [];
        public readonly List<Type> Queries = [];
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
        {
            Queries.Add(typeof(T));
            return Task.FromResult<IReadOnlyList<T>>(Rows.OfType<T>().Where(predicate.Compile()).ToArray());
        }
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public void Add<T>(T entity) where T : class { }
        public void Remove<T>(T entity) where T : class { }
        public void Touch(IVersionedEntity entity) { }
        public Task SaveAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => throw new NotImplementedException();
    }
}
