using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A custom role name is unique within its association (ignoring case), so Staff screens never offer two identical
    /// choices. Existing duplicates are renamed with a numeric suffix before the index is created.
    /// </summary>
    [DbContext(typeof(IAMDbContext))]
    [Migration("20261213160000_UniqueCustomRoleName")]
    public partial class UniqueCustomRoleName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                WITH ranked AS (
                    SELECT role_id, row_number() OVER (PARTITION BY owner_scope_type, owner_scope_id, lower(name) ORDER BY created_at, role_id) AS n
                    FROM role WHERE role_type = 'CUSTOM')
                UPDATE role r SET name = left(r.name, 140) || ' (' || ranked.n || ')', version = r.version + 1
                FROM ranked WHERE r.role_id = ranked.role_id AND ranked.n > 1;
                CREATE UNIQUE INDEX ux_role_custom_owner_name ON role (owner_scope_type, owner_scope_id, lower(name)) WHERE role_type = 'CUSTOM';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_role_custom_owner_name;");
        }
    }
}
