using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using PdfSharpCore.Pdf.IO;
using Xunit;
namespace BizConnect.InsightsAudit.UnitTests;
public sealed class CriticalRulesTests
{
    private sealed record Actor(Guid? AccountId,Guid? TenantId,string? Role,IReadOnlySet<string> Permissions):ICurrentActor;
    [Fact] public void Authorization_RequiresCurrentRolePermissionAndExactTenant()
    {
        var tenant=Guid.NewGuid();var id=Guid.NewGuid();var permissions=new HashSet<string>{"INSIGHTS_REPORT_READ"};
        var service=new ReportingService(new Actor(id,tenant,"CUSTOM",permissions),null!);
        Assert.Equal(id,service.Authorize(tenant,"INSIGHTS_REPORT_READ"));
        Assert.Equal(403,Assert.Throws<InsightsFailure>(()=>service.Authorize(Guid.NewGuid(),"INSIGHTS_REPORT_READ")).Status);
        Assert.Throws<InsightsFailure>(()=>service.Authorize(tenant,"INSIGHTS_FINANCIAL_READ"));
        Assert.Throws<InsightsFailure>(()=>new ReportingService(new Actor(id,tenant,"BUSINESS_OWNER",permissions),null!).Authorize(tenant,"INSIGHTS_REPORT_READ"));
        Assert.Throws<InsightsFailure>(()=>service.Authorize(null,"INSIGHTS_REPORT_READ"));
        Assert.Equal(id,new ReportingService(new Actor(id,null,"SUPER_ADMIN",permissions),null!).Authorize(null,"INSIGHTS_REPORT_READ"));
    }
    [Fact] public void Filters_RejectInvalidPeriodsPagesAndUnsupportedExpressions()
    {
        var now=DateTimeOffset.UtcNow;
        Assert.Throws<InsightsFailure>(()=>ReportingRules.Period(now,now));
        Assert.Throws<InsightsFailure>(()=>ReportingRules.Period(now.ToOffset(TimeSpan.FromHours(7)),now.AddDays(1)));
        Assert.Throws<InsightsFailure>(()=>ReportingRules.Page(1,101));
        Assert.Throws<InsightsFailure>(()=>ReportingCatalog.Validate("SELECT *",new(now,now.AddDays(1))));
        Assert.Throws<InsightsFailure>(()=>ReportingService.Validate(new(now,now.AddDays(1),Category:"TOKEN")));
    }
    [Fact] public void Catalog_DeclaresOwnedSemanticsWithoutRevenueOrRiskInference()
    {
        Assert.Equal("billing-payment-service",ReportingCatalog.DefinitionFor("PAYMENT_COLLECTED").Producer);
        Assert.Contains("GROSS_NOT_REVENUE",ReportingCatalog.DefinitionFor("PAYMENT_COLLECTED").Semantics);
        Assert.Equal("CURRENT_STATE_AT_CAPTURE",ReportingCatalog.DefinitionFor("CONNECTIONS").Semantics);
        Assert.DoesNotContain(ReportingCatalog.Definitions,x=>x.Code.Contains("REVENUE")||x.Family=="ENGAGEMENT");
    }
    [Fact] public void Csv_EscapesQuotedUnicodeAndFormulaInjection()
    {
        var bytes=ExportRenderer.Render("CSV",[ ["T\u00ean","=1+1","  @SUM(1)","a\"b"] ]);
        var text=Encoding.UTF8.GetString(bytes);
        Assert.Contains("T\u00ean",text);Assert.Contains("' =",ExportRenderer.Cell(" =1"));
        Assert.Contains("\"'=1+1\"",text);Assert.Contains("\"'  @SUM(1)\"",text);Assert.Contains("\"a\"\"b\"",text);
    }
    [Fact] public void Xlsx_ContainsUnicodeInlineTextWithoutExecutableFormulas()
    {
        using var memory=new MemoryStream(ExportRenderer.Render("XLSX",[ ["H\u1ed9i vi\u00ean","=1+1"] ]));
        using var zip=new ZipArchive(memory);using var stream=zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();var xml=XDocument.Load(stream);
        Assert.Contains("H\u1ed9i vi\u00ean",xml.ToString());Assert.DoesNotContain(xml.Descendants(),x=>x.Name.LocalName=="f");
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
    }
    [Fact] public void Pdf_IsReadableUnicodeDocumentAndStorageRejectsTraversal()
    {
        var bytes=ExportRenderer.Render("PDF",[ ["B\u00e1o c\u00e1o h\u1ed9i vi\u00ean","100"] ],OperatingSystem.IsWindows()?"Arial":"DejaVu Sans");
        using var stream=new MemoryStream(bytes);using var document=PdfReader.Open(stream,PdfDocumentOpenMode.ReadOnly);Assert.Equal(1,document.PageCount);Assert.True(bytes.Length>500);
        var root=Path.Combine(Path.GetTempPath(),"insights-invalid-"+Guid.NewGuid().ToString("N"));
        Assert.Throws<InsightsFailure>(()=>new LocalExportFiles(root).Delete("../secret.csv"));Assert.False(Directory.Exists(root));
    }
}
