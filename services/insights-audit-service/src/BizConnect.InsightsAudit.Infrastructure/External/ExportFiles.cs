using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using BizConnect.InsightsAudit.Domain.Rules;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;
namespace BizConnect.InsightsAudit.Infrastructure.External;
public interface IExportFiles
{
    Task WriteAsync(string key,byte[] bytes,CancellationToken ct);
    Task<byte[]> ReadAsync(string key,CancellationToken ct);
    void Delete(string key);
}
public sealed class LocalExportFiles(string root) : IExportFiles
{
    private string PathFor(string key)
    {
        ReportingRules.Require(System.Text.RegularExpressions.Regex.IsMatch(key,@"^[0-9a-f]{32}\.(csv|xlsx|pdf)$"),"INVALID_OBJECT_KEY");
        var directory=Path.GetFullPath(root);
        Directory.CreateDirectory(directory);
        // Refuse symlinks/reparse points on every existing ancestor and object.
        for(var parent=new DirectoryInfo(directory);parent is not null;parent=parent.Parent)
            ReportingRules.Require(!parent.Attributes.HasFlag(FileAttributes.ReparsePoint),"UNSAFE_STORAGE_PATH",503);
        var path=Path.Combine(directory,key);
        ReportingRules.Require(!File.Exists(path)||!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint),"UNSAFE_STORAGE_PATH",503);
        return path;
    }
    public async Task WriteAsync(string key,byte[] bytes,CancellationToken ct)
    {
        var path=PathFor(key);var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { await File.WriteAllBytesAsync(temporary,bytes,ct); File.Move(temporary,path,true); }
        finally { if(File.Exists(temporary))File.Delete(temporary); }
    }
    public Task<byte[]> ReadAsync(string key,CancellationToken ct)=>File.ReadAllBytesAsync(PathFor(key),ct);
    public void Delete(string key) { var path=PathFor(key); if(File.Exists(path))File.Delete(path); }
}
public static class ExportRenderer
{
    public static string Cell(string value)
    {
        // Spreadsheet formula injection applies to CSV as well as imported text.
        var trimmed=value.TrimStart();
        return trimmed.Length>0 && "=+-@\t\r".Contains(trimmed[0])?"'"+value:value;
    }
    public static byte[] Render(string format,IReadOnlyList<string[]> rows,string fontFamily="DejaVu Sans") => format switch {
        "CSV"=>Encoding.UTF8.GetBytes("\uFEFF"+string.Join("\r\n",rows.Select(row=>string.Join(",",row.Select(x=>"\""+Cell(x).Replace("\"","\"\"")+"\""))))+"\r\n"),
        "XLSX"=>Workbook(rows),"PDF"=>Document(rows,fontFamily), _=>throw new InsightsFailure(400,"FORMAT_NOT_SUPPORTED")
    };
    private static byte[] Workbook(IReadOnlyList<string[]> rows)
    {
        using var output=new MemoryStream();
        using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)) {
            void Write(string name,string content) {using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(content);}
            Write("[Content_Types].xml","<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Write("_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Write("xl/workbook.xml","<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Report\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Write("xl/_rels/workbook.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var data=new XElement(ns+"sheetData",rows.Select((row,i)=>new XElement(ns+"row",new XAttribute("r",i+1),row.Select((value,j)=>new XElement(ns+"c",new XAttribute("r",Column(j)+(i+1).ToString(CultureInfo.InvariantCulture)),new XAttribute("t","inlineStr"),new XElement(ns+"is",new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),value)))))));
            Write("xl/worksheets/sheet1.xml",new XElement(ns+"worksheet",data).ToString(SaveOptions.DisableFormatting));
        }
        return output.ToArray();
    }
    private static string Column(int i) { var value=""; do{value=(char)('A'+i%26)+value;i=i/26-1;}while(i>=0);return value; }
    private static byte[] Document(IReadOnlyList<string[]> rows,string fontFamily)
    {
        using var document=new PdfDocument();
        var font=new XFont(fontFamily,9,XFontStyle.Regular);XGraphics? graphics=null;double y=0;
        try {
            foreach(var row in rows) {
                // Wrap rather than truncate Unicode text. The deployment must provide the
                // configured Unicode font; failure leaves the job FAILED, never a fake PDF.
                var text=string.Join(" | ",row);
                while(text.Length>0) {
                    if(graphics is null || y>760){graphics?.Dispose();var page=document.AddPage();page.Size=PdfSharpCore.PageSize.A4;graphics=XGraphics.FromPdfPage(page);y=35;}
                    var length=Math.Min(text.Length,110);
                    while(length>1 && graphics.MeasureString(text[..length],font).Width>520)length--;
                    if(length<text.Length && char.IsHighSurrogate(text[length-1]))length--;
                    graphics.DrawString(text[..length],font,XBrushes.Black,new XPoint(35,y));y+=14;text=text[length..];
                }
                y+=4;
            }
            using var stream=new MemoryStream();document.Save(stream,false);return stream.ToArray();
        } finally{graphics?.Dispose();}
    }
}
