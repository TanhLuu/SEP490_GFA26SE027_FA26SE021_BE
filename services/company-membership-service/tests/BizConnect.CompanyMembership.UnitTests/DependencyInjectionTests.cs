using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetTier;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class DependencyInjectionTests
{
    private sealed class StubBusinessActor : IBusinessActor
    {
        public Guid AccountId => Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => throw new BusinessException(403, "FORBIDDEN");
    }

    private sealed class StubCompanyStore : ICompanyStore
    {
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => throw new NotImplementedException();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct) => throw new NotImplementedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class => throw new NotImplementedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<CompanyLookupItem>> ActiveCompaniesAsync(string search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipTier>> TiersAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipRequirement>> RequirementsAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, Guid? companyId, string? search, int page, int pageSize, CancellationToken ct) => throw new NotImplementedException();
        public void Add<T>(T entity) where T : class { }
        public void Remove<T>(T entity) where T : class { }
        public void Touch(IVersionedEntity entity) { }
        public Task SaveAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class StubTargetTenantValidation : ITargetTenantValidation
    {
        public Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct) => throw new NotImplementedException();
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task AddApplication_PreservesExistingRegistrations()
    {
        IServiceCollection services = new ServiceCollection();
        var existing = ServiceDescriptor.Singleton(typeof(object), new object());
        services.Add(existing);

        var result = services.AddApplication();

        Assert.Same(services, result);
        Assert.Contains(existing, services);

        // MediatR smoke test: verify resolution and query dispatch
        services.AddSingleton<IBusinessActor>(new StubBusinessActor());
        services.AddSingleton<ICompanyStore>(new StubCompanyStore());
        services.AddSingleton<ITargetTenantValidation>(new StubTargetTenantValidation());

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        Assert.NotNull(mediator);

        var query = new GetTierQuery(Guid.NewGuid(), Guid.NewGuid());
        var ex = await Assert.ThrowsAsync<BusinessException>(() => mediator.Send(query));
        Assert.Equal("FORBIDDEN", ex.Code);
    }
}
