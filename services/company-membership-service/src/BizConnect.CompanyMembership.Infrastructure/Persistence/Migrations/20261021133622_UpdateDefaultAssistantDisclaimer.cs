using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateDefaultAssistantDisclaimer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Explicit types: this data operation must not depend on a model that later migrations re-qualify.
            migrationBuilder.UpdateData(
                table: "AssociationAiPolicy",
                keyColumns: new[] { "scope_key" },
                keyColumnTypes: new[] { "character varying(40)" },
                keyValues: new object[] { "PLATFORM" },
                columns: new[] { "disclaimer" },
                columnTypes: new[] { "character varying(4000)" },
                values: new object[] { "Thông tin do trợ lý AI cung cấp chỉ để tham khảo, không phải tư vấn pháp lý. Vui lòng đối chiếu tài liệu chính thức và liên hệ hiệp hội khi cần xác nhận." });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Explicit types: this data operation must not depend on a model that later migrations re-qualify.
            migrationBuilder.UpdateData(
                table: "AssociationAiPolicy",
                keyColumns: new[] { "scope_key" },
                keyColumnTypes: new[] { "character varying(40)" },
                keyValues: new object[] { "PLATFORM" },
                columns: new[] { "disclaimer" },
                columnTypes: new[] { "character varying(4000)" },
                values: new object[] { "Thông tin do trợ lý AI cung cấp chỉ để tham khảo. Vui lòng đối chiếu tài liệu chính thức và liên hệ hiệp hội khi cần xác nhận." });
        }
    }
}
