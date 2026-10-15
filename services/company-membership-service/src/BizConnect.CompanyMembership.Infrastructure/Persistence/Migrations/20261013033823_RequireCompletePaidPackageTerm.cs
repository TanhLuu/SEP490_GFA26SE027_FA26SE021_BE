using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RequireCompletePaidPackageTerm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageSubscription_term",
                table: "MembershipPackageSubscription");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageSubscription_term",
                table: "MembershipPackageSubscription",
                sql: "(status = 'PAID' AND starts_at IS NOT NULL AND ends_at IS NOT NULL AND ends_at > starts_at) OR (status <> 'PAID' AND starts_at IS NULL AND ends_at IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageSubscription_term",
                table: "MembershipPackageSubscription");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageSubscription_term",
                table: "MembershipPackageSubscription",
                sql: "(status = 'PAID' AND starts_at IS NOT NULL AND ends_at > starts_at) OR (status <> 'PAID' AND starts_at IS NULL AND ends_at IS NULL)");
        }
    }
}
