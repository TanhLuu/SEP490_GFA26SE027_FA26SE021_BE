using BizConnect.Testing.Integration;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

// Feature 12 "Notifications" of the Test Report.
public sealed class SystemEmailSeedTests(NotificationDatabase fixture) : IClassFixture<NotificationDatabase>
{
    [Fact(DisplayName = "IT-NOTIFY-003: Each start adds missing system emails and never turns back on the ones SA turned off")]
    public async Task IT_NOTIFY_003_StartupReconcilesSystemEmails()
    {
        await fixture.Execute("""TRUNCATE public.notification_template_version, public.notification_template CASCADE;""");
        await using (var api = fixture.Api(seedAtStartup: true))
        {
            using var client = api.CreateClient();
        }
        Assert.Equal(6, await fixture.Scalar("""SELECT count(*)::int FROM public.notification_template_version WHERE is_active"""));

        // The administrator turns every email off, and a later release ships a template this database lacks.
        await fixture.Execute("""UPDATE public.notification_template_version SET is_active=false WHERE is_active;""");
        await fixture.Execute("""
            SET session_replication_role = replica; -- the fixture bypasses the history guard to fake an older database
            DELETE FROM public.notification_template_version v USING public.notification_template t
            WHERE v.notification_template_id = t.notification_template_id AND t.code = 'ASSOCIATION_STAFF_WELCOME_EMAIL';
            DELETE FROM public.notification_template WHERE code = 'ASSOCIATION_STAFF_WELCOME_EMAIL';
            SET session_replication_role = origin;
            """);
        await using (var api = fixture.Api(seedAtStartup: true))
        {
            using var client = api.CreateClient();
        }
        await SystemSeedCommand.RunAsync(fixture.ConnectionString, "notification", "Notification");

        // Checked on every start: the missing template is added and active, the ones turned off stay off.
        Assert.Equal(1, await fixture.Scalar("""SELECT count(*)::int FROM public.notification_template_version WHERE is_active"""));
        Assert.Equal(1, await fixture.Scalar("""
            SELECT count(*)::int FROM public.notification_template_version v JOIN public.notification_template t USING (notification_template_id)
            WHERE v.is_active AND t.code = 'ASSOCIATION_STAFF_WELCOME_EMAIL'
            """));
    }
}
