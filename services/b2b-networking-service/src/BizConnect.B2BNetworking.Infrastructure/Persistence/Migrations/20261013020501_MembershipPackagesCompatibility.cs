using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembershipPackagesCompatibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""

ALTER TABLE "CompanyMembershipProjection" RENAME COLUMN "TierId" TO "PackageId";
ALTER TABLE "CompanyMembershipProjection" ALTER COLUMN "PackageId" DROP NOT NULL;

""");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Membership package data requires an explicit backup and compatibility conversion before downgrade.");
    }
}
