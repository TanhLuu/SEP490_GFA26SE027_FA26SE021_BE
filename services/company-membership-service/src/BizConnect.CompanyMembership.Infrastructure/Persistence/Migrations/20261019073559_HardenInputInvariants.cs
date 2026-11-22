using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenInputInvariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_PackageVersion_payable_price",
                table: "MembershipPackageVersion",
                sql: "price BETWEEN 1000 AND 50000000 AND price = round(price,0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PackagePromotion_whole_money",
                table: "MembershipPackagePromotion",
                sql: "(discount_type <> 'AMOUNT' OR discount_value = round(discount_value,0)) AND (max_discount_amount IS NULL OR max_discount_amount = round(max_discount_amount,0))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MembershipPackage_payable_price",
                table: "MembershipPackage",
                sql: "price IS NULL OR (price BETWEEN 1000 AND 50000000 AND price = round(price,0))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Company_phone_format",
                table: "Company",
                sql: "phone IS NULL OR (length(phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND phone LIKE '0%')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Company_tax_format",
                table: "Company",
                sql: "length(tax_id) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(tax_id,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PackageVersion_payable_price",
                table: "MembershipPackageVersion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PackagePromotion_whole_money",
                table: "MembershipPackagePromotion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MembershipPackage_payable_price",
                table: "MembershipPackage");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Company_phone_format",
                table: "Company");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Company_tax_format",
                table: "Company");
        }
    }
}
