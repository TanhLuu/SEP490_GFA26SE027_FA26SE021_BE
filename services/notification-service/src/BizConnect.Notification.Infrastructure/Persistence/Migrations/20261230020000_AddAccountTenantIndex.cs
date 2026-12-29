using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.Notification.Infrastructure.Persistence.Migrations;

/// <summary>Adds the shared list of the associations that have notified an account. Raw SQL only: the EF model does not
/// change. The association migration <c>IndexAccountTenants</c> fills it.</summary>
[DbContext(typeof(NotificationDbContext))]
[Migration("20261230020000_AddAccountTenantIndex")]
public sealed class AddAccountTenantIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(AccountTenants.Index.CreateSql);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(AccountTenants.Index.DropSql);
}
