using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameB2BPostBenefit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MembershipBenefitDefinition",
                keyColumn: "code",
                keyValue: "B2B_ACTIVE_BUSINESS_NEED",
                columns: new[] { "description", "name", "unit" },
                values: new object[] { "Số bài đăng B2B được mở cùng lúc trong mỗi hiệp hội; đóng bài sẽ trả lại suất.", "Bài đăng B2B đang mở", "bài đăng" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MembershipBenefitDefinition",
                keyColumn: "code",
                keyValue: "B2B_ACTIVE_BUSINESS_NEED",
                columns: new[] { "description", "name", "unit" },
                values: new object[] { "Số nhu cầu đang hoạt động trong từng hiệp hội.", "Nhu cầu B2B đang hoạt động", "nhu cầu" });
        }
    }
}
