using System.Security.Cryptography;
using System.Text;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.EmailDelivery;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class AdministrationPersistenceTests
{
    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Language_free_versions_switch_one_active_preserve_history_and_replay_without_duplicate_delivery()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync(); await Seed(fixture);
        var cipher = new CredentialCipher(new Keys());
        await using var inspect = fixture.Context();
        var template = await inspect.NotificationTemplates.FirstAsync(t => t.Code == "EMAIL_VERIFICATION_EMAIL");
        var original = await inspect.NotificationTemplateVersions.AsNoTracking().SingleAsync(v => v.NotificationTemplateId == template.NotificationTemplateId);
        await Run(fixture, cipher, s => s.SetTemplateVersionActive(template.NotificationTemplateId, original.TemplateVersionId, new(null), default));
        var next = await Run(fixture, cipher, s => s.CreateTemplateVersion(template.NotificationTemplateId,
            new("New subject", original.BodyTemplate), default));
        Assert.Equal(2, next.VersionNo);
        await Run(fixture, cipher, s => s.SetTemplateVersionActive(template.NotificationTemplateId, next.TemplateVersionId,
            new(original.TemplateVersionId), default));
        var store = new PostgresEmailDeliveryStore(inspect, TimeProvider.System);
        Assert.Equal(next.TemplateVersionId, (await store.GetActiveTemplateAsync("EMAIL_VERIFICATION", default)).VersionId);
        var requestId = Guid.NewGuid(); var accountId = Guid.NewGuid();
        var claim = await store.ClaimAsync(new(requestId, accountId, "EMAIL_VERIFICATION", template.NotificationTopicId,
            next.TemplateVersionId, GlobalSmtp.ProviderId), default);
        await store.CompleteAsync(claim.ClaimedAttemptId!.Value, new(TransportCategory.Success), default);
        Assert.True((await store.FindAsync(new(requestId, accountId, "EMAIL_VERIFICATION"), default))!.Accepted);
        Assert.Single(await inspect.DeliveryAttempts.ToArrayAsync());
        await Assert.ThrowsAsync<AdminFault>(() => store.FindAsync(new(requestId, Guid.NewGuid(), "EMAIL_VERIFICATION"), default));
        var versions = (await Run(fixture, cipher, s => s.GetTemplate(template.NotificationTemplateId, default))).Versions;
        Assert.Single(versions, v => v.IsActive);
        Assert.Equal(original.BodyTemplate, versions.Single(v => v.TemplateVersionId == original.TemplateVersionId).BodyTemplate);
        var conflict = await Assert.ThrowsAsync<AdminFault>(() => Run(fixture, cipher,
            s => s.SetTemplateVersionActive(template.NotificationTemplateId, original.TemplateVersionId, new(original.TemplateVersionId), default)));
        Assert.Equal(409, conflict.Status);
    }
    [Fact,Trait("Suite","Infrastructure")]
    public async Task Configuration_encrypts_preserves_replaces_and_survives_restart_with_optimistic_conflicts()
    {
        await using var fixture=new PostgresFixture(); await fixture.InitializeAsync(); await Seed(fixture);
        var cipher=new CredentialCipher(new Keys());
        await using var inspect=fixture.Context(); var provider=await inspect.NotificationProviders.FirstAsync(p=>p.ProviderCode=="SMTP");
        var secret=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var request=new SaveEmailConfiguration(provider.NotificationProviderId,null,"mail.example.test",2525,SmtpSecurityMode.STARTTLS,
            EmailAuthType.USER_PASSWORD,"mailer@example.test",secret,"mailer@example.test","BizConnect",null);
        Assert.False((await Run(fixture,cipher,s=>s.GetConfiguration(default))).Configured);
        var created=await Run(fixture,cipher,s=>s.SaveConfiguration(request,Actor,default));
        Assert.Equal(0,created.Version); Assert.True(created.CredentialConfigured); Assert.Equal(CatalogStatus.INACTIVE,created.Status);
        var persisted=await inspect.EmailConfigurations.AsNoTracking().SingleAsync(); var original=persisted.CredentialCiphertext!.ToArray();
        Assert.NotEqual(Encoding.UTF8.GetBytes(secret),original); Assert.Equal(secret,cipher.Unprotect(original,persisted.CredentialKeyVersion!,persisted.EmailConfigurationId));
        var preserved=await Run(fixture,cipher,s=>s.SaveConfiguration(request with {Version=created.Version,Credential=null,FromDisplayName="Edited"},Actor,default));
        Assert.Equal(1,preserved.Version); Assert.Equal(original,(await inspect.EmailConfigurations.AsNoTracking().SingleAsync()).CredentialCiphertext);
        var conflict=await Assert.ThrowsAsync<AdminFault>(()=>Run(fixture,cipher,s=>s.SaveConfiguration(request with {Version=0,Credential=null},Actor,default)));
        Assert.Equal(409,conflict.Status);
        var replacement=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var replaced=await Run(fixture,cipher,s=>s.SaveConfiguration(request with {Version=preserved.Version,Credential=replacement},Actor,default));
        persisted=await inspect.EmailConfigurations.AsNoTracking().SingleAsync(); Assert.NotEqual(original,persisted.CredentialCiphertext);
        Assert.Equal(replacement,cipher.Unprotect(persisted.CredentialCiphertext!,persisted.CredentialKeyVersion!,persisted.EmailConfigurationId));
        var active=await Run(fixture,cipher,s=>s.SetConfigurationActive(new(replaced.Version),Actor,true,default)); Assert.Equal(CatalogStatus.ACTIVE,active.Status);
        var inactive=await Run(fixture,cipher,s=>s.SetConfigurationActive(new(active.Version),Actor,false,default)); Assert.Equal(CatalogStatus.INACTIVE,inactive.Status);
        await Seed(fixture); var restarted=await Run(fixture,cipher,s=>s.GetConfiguration(default));
        // PostgreSQL timestamps have microsecond precision; response values before a fresh read can include sub-microsecond ticks.
        Assert.Equal(inactive with { CreatedAt=restarted.Configuration!.CreatedAt,UpdatedAt=restarted.Configuration.UpdatedAt },restarted.Configuration);
        Assert.InRange((inactive.CreatedAt-restarted.Configuration.CreatedAt).Ticks,0,9);
        Assert.InRange((inactive.UpdatedAt-restarted.Configuration.UpdatedAt).Ticks,0,9);
        Assert.Equal(persisted.CredentialCiphertext,(await inspect.EmailConfigurations.AsNoTracking().SingleAsync()).CredentialCiphertext);
        Assert.Equal(CatalogStatus.ACTIVE,(await inspect.NotificationProviders.AsNoTracking().SingleAsync(p=>p.NotificationProviderId==provider.NotificationProviderId)).Status);
        var reactivated=await Run(fixture,cipher,s=>s.SetConfigurationActive(new(inactive.Version),Actor,true,default));
        async Task<int> Race(string name)
        { try { await Run(fixture,cipher,s=>s.SaveConfiguration(request with {Version=reactivated.Version,Credential=null,FromDisplayName=name},Actor,default)); return 200; }
          catch(AdminFault fault) { return fault.Status; } }
        Assert.Equal(new[]{200,409},(await Task.WhenAll(Race("Admin A"),Race("Admin B"))).Order().ToArray());
        var validation=await Run(fixture,cipher,s=>s.ValidateConfiguration(default)); Assert.True(validation.ConfigurationValid); Assert.True(validation.ConnectionVerified);
        Assert.Empty(await inspect.DeliveryAttempts.ToListAsync());
    }
    [Fact,Trait("Suite","Infrastructure")]
    public async Task Template_versions_allocate_concurrently_switch_one_active_and_preserve_immutable_history_and_seed()
    {
        await using var fixture=new PostgresFixture(); await fixture.InitializeAsync(); await Seed(fixture);
        var cipher=new CredentialCipher(new Keys()); await using var inspect=fixture.Context();
        var template=await inspect.NotificationTemplates.FirstAsync(t=>t.Code=="EMAIL_VERIFICATION_EMAIL");
        var original=await inspect.NotificationTemplateVersions.AsNoTracking().SingleAsync(v=>v.NotificationTemplateId==template.NotificationTemplateId);
        var seeded=await inspect.NotificationTemplateVersions.CountAsync(); // Catalog size is owned by the seed, not this test.
        var content=new NewTemplateVersion("Updated subject","Hello {{displayName}} {{actionUrl}} {{expiresAt}}");
        var versions=await Task.WhenAll(Run(fixture,cipher,s=>s.CreateTemplateVersion(template.NotificationTemplateId,content,default)),
            Run(fixture,cipher,s=>s.CreateTemplateVersion(template.NotificationTemplateId,content with {SubjectTemplate="Another subject"},default)));
        Assert.Equal(new[]{2,3},versions.Select(v=>v.VersionNo).Order().ToArray());
        var first=await Run(fixture,cipher,s=>s.SetTemplateVersionActive(template.NotificationTemplateId,original.TemplateVersionId,new(null),default));
        async Task<int> Race(TemplateVersionView target)
        { try { await Run(fixture,cipher,s=>s.SetTemplateVersionActive(template.NotificationTemplateId,target.TemplateVersionId,new(first.TemplateVersionId),default)); return 200; }
          catch(AdminFault fault) { return fault.Status; } }
        Assert.Equal(new[]{200,409},(await Task.WhenAll(versions.Select(Race))).Order().ToArray());
        var all=await Run(fixture,cipher,s=>s.GetTemplate(template.NotificationTemplateId,default)); Assert.Equal(3,all.Versions.Length); Assert.Single(all.Versions,v=>v.IsActive);
        var historical=all.Versions.Single(v=>v.TemplateVersionId==first.TemplateVersionId); Assert.False(historical.IsActive); Assert.NotNull(historical.ActivatedAt);
        var exception=await Assert.ThrowsAsync<PostgresException>(()=>fixture.SqlAsync("UPDATE notification_template_version SET body_template='overwrite' WHERE template_version_id=$1",first.TemplateVersionId)); Assert.Equal("23514",exception.SqlState);
        exception=await Assert.ThrowsAsync<PostgresException>(()=>fixture.SqlAsync("DELETE FROM notification_template_version WHERE template_version_id=$1",first.TemplateVersionId)); Assert.Equal("23514",exception.SqlState);
        exception=await Assert.ThrowsAsync<PostgresException>(()=>fixture.SqlAsync("UPDATE notification_template_version SET is_active=true WHERE template_version_id=$1",first.TemplateVersionId)); Assert.Equal("23505",exception.SqlState);
        await Seed(fixture); var after=await Run(fixture,cipher,s=>s.GetTemplate(template.NotificationTemplateId,default));
        Assert.Equal(all.Versions,after.Versions); Assert.Equal(original.BodyTemplate,historical.BodyTemplate);
        Assert.Equal(seeded+2,await inspect.NotificationTemplateVersions.CountAsync()); Assert.Empty(await inspect.DeliveryAttempts.ToListAsync());
    }
}
