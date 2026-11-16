using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Starting industry catalog, so a new system has industries before the Super Admin edits them. Identifiers are
    /// derived from the code (same on every machine); existing codes are left as they are, so renamed or deactivated
    /// industries keep the administrator's choice.
    /// </summary>
    public partial class SeedIndustryCatalog : Migration
    {
        private const string Catalog = """
            ('MANUFACTURING', 'Sản xuất công nghiệp'),
            ('FOOD_PROCESSING', 'Chế biến nông sản và thực phẩm'),
            ('TEXTILE_GARMENT', 'Dệt may và da giày'),
            ('CONSTRUCTION', 'Xây dựng và vật liệu xây dựng'),
            ('REAL_ESTATE', 'Bất động sản'),
            ('LOGISTICS', 'Vận tải, kho bãi và logistics'),
            ('WHOLESALE_RETAIL', 'Thương mại bán buôn và bán lẻ'),
            ('IMPORT_EXPORT', 'Xuất nhập khẩu'),
            ('IT_SOFTWARE', 'Công nghệ thông tin và phần mềm'),
            ('ELECTRONICS', 'Điện và điện tử'),
            ('MECHANICAL', 'Cơ khí và chế tạo máy'),
            ('CHEMICAL_PLASTIC', 'Hóa chất, nhựa và cao su'),
            ('PACKAGING_PRINTING', 'Bao bì và in ấn'),
            ('FINANCE_BANKING', 'Tài chính, ngân hàng và bảo hiểm'),
            ('ACCOUNTING_LEGAL', 'Kế toán, kiểm toán và tư vấn pháp lý'),
            ('MARKETING_MEDIA', 'Truyền thông, quảng cáo và tiếp thị'),
            ('HOSPITALITY_TOURISM', 'Du lịch, khách sạn và nhà hàng'),
            ('EDUCATION_TRAINING', 'Giáo dục và đào tạo'),
            ('HEALTHCARE_PHARMA', 'Y tế và dược phẩm'),
            ('AGRICULTURE_FISHERY', 'Nông nghiệp và thủy sản'),
            ('ENERGY_ENVIRONMENT', 'Năng lượng và môi trường'),
            ('FURNITURE_WOOD', 'Gỗ và nội thất'),
            ('COSMETICS_CONSUMER', 'Mỹ phẩm và hàng tiêu dùng'),
            ('HR_SERVICES', 'Dịch vụ nhân sự và việc làm')
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                INSERT INTO "Industry" (industry_id, code, name, status)
                SELECT md5('bizconnect:industry:' || v.code)::uuid, v.code, v.name, 'ACTIVE'
                FROM (VALUES
                {Catalog}
                ) AS v(code, name)
                ON CONFLICT (code) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Only the rows this migration created and no company uses.
            migrationBuilder.Sql($"""
                DELETE FROM "Industry" i
                USING (VALUES
                {Catalog}
                ) AS v(code, name)
                WHERE i.code = v.code AND i.industry_id = md5('bizconnect:industry:' || v.code)::uuid
                  AND NOT EXISTS (SELECT 1 FROM "CompanyIndustry" ci WHERE ci.industry_id = i.industry_id);
                """);
        }
    }
}
