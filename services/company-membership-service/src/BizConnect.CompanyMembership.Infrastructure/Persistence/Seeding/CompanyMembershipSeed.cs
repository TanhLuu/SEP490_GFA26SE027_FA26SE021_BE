using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using BizConnect.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Seeding;

/// <summary>Only missing shared reference rows are inserted; administrator edits survive replay.</summary>
public sealed class CompanyMembershipSeed(CompanyMembershipDbContext db)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732818, 1)", ct);
        var initialized = await SystemSeedState.IsCompleteAsync(db, ct);
        if (initialized) return;
        await db.Database.ExecuteSqlRawAsync(ReferenceSql, ct);
        await SystemSeedState.CompleteAsync(db, ct);
        await tx.CommitAsync(ct);
    }

    private const string Documents = """
        ('b836c745-9d49-4a54-8578-02f5d1ad0001'::uuid, 'BUSINESS_REGISTRATION_CERTIFICATE', 'Giấy chứng nhận đăng ký doanh nghiệp', 'Giấy tờ bắt buộc để xét duyệt hồ sơ doanh nghiệp.', true),
        ('b836c745-9d49-4a54-8578-02f5d1ad0002'::uuid, 'EVIDENCE', 'Tài liệu bổ sung', NULL, false)
        """;

    // Data transformation for existing dossiers only; migrations never create an unused default row.
    internal static string LegacyDocumentTypesSql => $$"""
        INSERT INTO "RegistrationDocumentType" (document_type_id, code, name, description, status, is_required, version)
        SELECT coalesce(d.id, gen_random_uuid()), legacy.document_type,
            coalesce(d.name, 'Giấy tờ bổ sung cũ ' || row_number() OVER (ORDER BY legacy.document_type)),
            d.description, CASE WHEN d.id IS NULL THEN 'INACTIVE' ELSE 'ACTIVE' END, coalesce(d.required, false), 0
        FROM (SELECT DISTINCT document_type FROM "BusinessRegistrationDocument") legacy
        LEFT JOIN (VALUES {{Documents}}) AS d(id,code,name,description,required) ON d.code=legacy.document_type
        WHERE NOT EXISTS (SELECT 1 FROM "RegistrationDocumentType" t WHERE t.code=legacy.document_type);
        """;

    private static string ReferenceSql => $$"""
        INSERT INTO public."Industry" (industry_id, code, name, status)
        SELECT md5('bizconnect:industry:' || v.code)::uuid, v.code, v.name, 'ACTIVE'
        FROM (VALUES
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
        ) AS v(code,name) ON CONFLICT (code) DO NOTHING;
        INSERT INTO public."RegistrationDocumentType" (document_type_id,code,name,description,is_required,status,version)
        SELECT id,code,name,description,required,'ACTIVE',0 FROM (VALUES {{Documents}}) AS d(id,code,name,description,required)
        ON CONFLICT (code) DO NOTHING;
        INSERT INTO public."AssociationAiPolicy" (scope_key,tenant_id,disclaimer,no_evidence_message,updated_at,version)
        VALUES ('PLATFORM',NULL,'Thông tin do trợ lý AI cung cấp chỉ để tham khảo, không phải tư vấn pháp lý. Vui lòng đối chiếu tài liệu chính thức và liên hệ hiệp hội khi cần xác nhận.','Không tìm thấy thông tin phù hợp trong tài liệu của hiệp hội. Vui lòng liên hệ hiệp hội để được hướng dẫn.',now(),0)
        ON CONFLICT (scope_key) DO NOTHING;
        """;
}

public sealed class CompanyMembershipSeedStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CompanyMembershipSeed>().SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
