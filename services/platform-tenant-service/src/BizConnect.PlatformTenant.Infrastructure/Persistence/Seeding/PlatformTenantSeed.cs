using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using BizConnect.Persistence;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Seeding;

/// <summary>Registers the implemented feature/quota catalog without changing administrator choices or sold plans.</summary>
public sealed class PlatformTenantSeed(PlatformTenantDbContext db)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732820, 1)", ct);
        var initialized = await SystemSeedState.IsCompleteAsync(db, ct);
        if (initialized) return;
        foreach (var feature in ImplementedCatalog.Definition.Features)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO feature_definitions (feature_id,code,name,description,status)
                VALUES (md5({"bizconnect:feature:" + feature.Code})::uuid,{feature.Code},{feature.Name},{feature.Description},'ACTIVE')
                ON CONFLICT (code) DO NOTHING;
                """, ct);
        foreach (var quota in ImplementedCatalog.Definition.Quotas)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO quota_definitions (quota_id,code,name,unit,description)
                VALUES (md5({"bizconnect:quota:" + quota.Code})::uuid,{quota.Code},{quota.Name},{quota.Unit ?? "COUNT"},{quota.Description})
                ON CONFLICT (code) DO NOTHING;
                """, ct);
        await SystemSeedState.CompleteAsync(db, ct);
        await tx.CommitAsync(ct);
    }
    // Frozen compatibility for plans that existed before capability enforcement; never run by SeedAsync.
    internal const string LegacyCorePlanBackfillSql = """
        INSERT INTO feature_definitions (feature_id, code, name, description, status)
        SELECT id::uuid, code, name, description, 'ACTIVE' FROM (VALUES
               ('a2000000-0000-4000-8000-000000000001', 'MEMBERSHIP_ACTIVATION', 'Kích hoạt hội viên', 'Duyệt và kích hoạt lại hội viên.'),
               ('a2000000-0000-4000-8000-000000000002', 'EVENT_CREATION', 'Tạo sự kiện', 'Tạo sự kiện thủ công hoặc xác nhận đề xuất AI.')) AS legacy(id,code,name,description)
        WHERE EXISTS (SELECT 1 FROM plan_versions)
        ON CONFLICT (code) DO NOTHING;
        INSERT INTO plan_version_features (plan_version_id, feature_id)
        SELECT v.plan_version_id, f.feature_id FROM plan_versions v CROSS JOIN feature_definitions f
        WHERE f.code IN ('MEMBERSHIP_ACTIVATION', 'EVENT_CREATION')
        ON CONFLICT (plan_version_id, feature_id) DO NOTHING;
        """;
    // Frozen compatibility for plans that existed before capability enforcement; never run by SeedAsync.
    internal const string LegacyGroupedPlanBackfillSql = """
        INSERT INTO feature_definitions (feature_id, code, name, description, status)
        SELECT id::uuid, code, name, description, 'ACTIVE' FROM (VALUES
               ('a3000000-0000-4000-8000-000000000001', 'SURVEYS', 'Khảo sát hội viên', 'Khảo sát và kết quả theo quyền và đối tượng tham gia.'),
               ('a3000000-0000-4000-8000-000000000002', 'B2B_NETWORKING', 'Xúc tiến và kết nối B2B', 'Nhu cầu, cơ hội, giới thiệu, kết nối, chat, lịch hẹn và kết quả hợp tác.'),
               ('a3000000-0000-4000-8000-000000000003', 'ADVANCED_ANALYTICS', 'Phân tích nâng cao', 'Báo cáo tổng hợp và phân tích mức độ tham gia hội viên.'),
               ('a3000000-0000-4000-8000-000000000004', 'REPORT_EXPORT', 'Xuất báo cáo', 'Xuất báo cáo CSV, Excel và PDF theo quyền đọc dữ liệu.')) AS legacy(id,code,name,description)
        WHERE EXISTS (SELECT 1 FROM plan_versions)
        ON CONFLICT (code) DO NOTHING;
        INSERT INTO plan_version_features (plan_version_id, feature_id)
        SELECT v.plan_version_id, f.feature_id FROM plan_versions v CROSS JOIN feature_definitions f
        WHERE f.code IN ('SURVEYS', 'B2B_NETWORKING', 'ADVANCED_ANALYTICS', 'REPORT_EXPORT')
        ON CONFLICT (plan_version_id, feature_id) DO NOTHING;
        """;
}

public sealed class PlatformTenantSeedStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PlatformTenantSeed>().SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
