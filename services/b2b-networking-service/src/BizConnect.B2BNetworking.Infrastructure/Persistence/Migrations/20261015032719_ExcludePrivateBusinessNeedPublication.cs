using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExcludePrivateBusinessNeedPublication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Private activation is not publication. Previously visible/private histories cannot
            // be reconstructed reliably; retain timestamps of non-private historical rows unchanged.
            migrationBuilder.Sql("""
                UPDATE "BusinessNeed" SET "PublishedAt" = NULL
                WHERE "Visibility" = 'PRIVATE' AND "PublishedAt" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Private activation timestamps cannot be reconstructed after publication cleanup.");
    }
}
