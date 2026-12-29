using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.Notification.Infrastructure.Persistence.AssociationMigrations;

/// <summary>Lists this association in <c>public.notification_account_tenants</c> for every account it has notified, now
/// and for each notification added later.</summary>
[DbContext(typeof(NotificationAssociationDbContext))]
[Migration("20261230020010_IndexAccountTenants")]
public sealed class IndexAccountTenants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(AccountTenants.Index.AttachSql(AccountTenants.Table));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(AccountTenants.Index.DetachSql(AccountTenants.Table));
}
