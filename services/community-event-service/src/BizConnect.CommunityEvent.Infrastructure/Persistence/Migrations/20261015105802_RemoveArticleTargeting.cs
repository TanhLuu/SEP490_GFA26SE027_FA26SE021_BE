using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveArticleTargeting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "article_audiences");

            migrationBuilder.DropCheckConstraint(
                name: "ck_articles_visibility",
                table: "articles");

            // Never broaden a previously targeted publication to all members automatically.
            // Keep its content as a draft for the association to review and publish again.
            migrationBuilder.Sql("""
                UPDATE articles
                SET visibility = 'MEMBERS_ONLY', status = 'DRAFT',
                    updated_at = GREATEST(updated_at, CURRENT_TIMESTAMP), version = version + 1
                WHERE visibility = 'TARGETED';

                UPDATE article_revisions
                SET snapshot = snapshot - 'Audiences' - 'audiences'
                WHERE snapshot ? 'Audiences' OR snapshot ? 'audiences';

                UPDATE article_revisions
                SET snapshot = jsonb_set(snapshot, '{Visibility}', '"MEMBERS_ONLY"'::jsonb)
                WHERE snapshot->>'Visibility' = 'TARGETED';

                UPDATE article_revisions
                SET snapshot = jsonb_set(snapshot, '{visibility}', '"MEMBERS_ONLY"'::jsonb)
                WHERE snapshot->>'visibility' = 'TARGETED';
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_articles_visibility",
                table: "articles",
                sql: "visibility IN ('PUBLIC', 'MEMBERS_ONLY')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_articles_visibility",
                table: "articles");

            migrationBuilder.CreateTable(
                name: "article_audiences",
                columns: table => new
                {
                    article_audience_id = table.Column<Guid>(type: "uuid", nullable: false),
                    article_id = table.Column<Guid>(type: "uuid", nullable: false),
                    audience_id = table.Column<Guid>(type: "uuid", nullable: false),
                    audience_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_article_audiences", x => x.article_audience_id);
                    table.CheckConstraint("ck_article_audiences_type", "audience_type IN ('MEMBERSHIP_PACKAGE', 'COMPANY', 'ACCOUNT')");
                    table.ForeignKey(
                        name: "FK_article_audiences_articles_article_id",
                        column: x => x.article_id,
                        principalTable: "articles",
                        principalColumn: "article_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_articles_visibility",
                table: "articles",
                sql: "visibility IN ('PUBLIC', 'MEMBERS_ONLY', 'TARGETED')");

            migrationBuilder.CreateIndex(
                name: "ux_article_audiences_article_type_target",
                table: "article_audiences",
                columns: new[] { "article_id", "audience_type", "audience_id" },
                unique: true);
        }
    }
}
