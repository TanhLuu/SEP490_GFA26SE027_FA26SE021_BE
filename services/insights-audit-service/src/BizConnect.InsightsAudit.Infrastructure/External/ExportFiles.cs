using BizConnect.InsightsAudit.Application.Features.Exports;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using BizConnect.InsightsAudit.Domain.Rules;
namespace BizConnect.InsightsAudit.Infrastructure.External;
public sealed class LocalExportFiles(string root) : IExportFiles
{
    private string PathFor(string key)
    {
        ReportingRules.Require(System.Text.RegularExpressions.Regex.IsMatch(key,@"^[0-9a-f]{32}\.xlsx$"),"INVALID_OBJECT_KEY");
        var directory=Path.GetFullPath(root);
        Directory.CreateDirectory(directory);
        // Refuse symlinks/reparse points on every existing ancestor and object.
        for(var parent=new DirectoryInfo(directory);parent is not null;parent=parent.Parent)
            ReportingRules.Require(!parent.Attributes.HasFlag(FileAttributes.ReparsePoint),"UNSAFE_STORAGE_PATH",InsightsFailureKind.Unavailable);
        var path=Path.Combine(directory,key);
        ReportingRules.Require(!File.Exists(path)||!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint),"UNSAFE_STORAGE_PATH",InsightsFailureKind.Unavailable);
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
/// <summary>Reports and audit logs are exported as a formatted Excel workbook.</summary>
public static class ExportRenderer
{
    public static byte[] Render(IReadOnlyList<string[]> rows,string sheetName="Báo cáo") => Workbook(rows,sheetName);
    // Cell styles (index into cellXfs): title, heading label, column header, body, then the result colours;
    // every body style has a banded twin at index + 1.
    private const int TitleStyle = 1, LabelStyle = 2, HeaderStyle = 3, BodyStyle = 4, SuccessStyle = 6, FailureStyle = 8, DeniedStyle = 10;
    private const string Styles =
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<fonts count=\"7\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"14\"/><color rgb=\"FF14532D\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"11\"/><color rgb=\"FF4B5563\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font>" +
        "<font><sz val=\"11\"/><color rgb=\"FF15803D\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"11\"/><color rgb=\"FFB91C1C\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"11\"/><color rgb=\"FFB45309\"/><name val=\"Calibri\"/></font></fonts>" +
        "<fills count=\"4\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
        "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF15803D\"/></patternFill></fill>" +
        "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFF0FDF4\"/></patternFill></fill></fills>" +
        "<borders count=\"2\"><border/><border><left style=\"thin\"><color rgb=\"FFD1D5DB\"/></left><right style=\"thin\"><color rgb=\"FFD1D5DB\"/></right>" +
        "<top style=\"thin\"><color rgb=\"FFD1D5DB\"/></top><bottom style=\"thin\"><color rgb=\"FFD1D5DB\"/></bottom></border></borders>" +
        "<cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"12\"><xf/>" +
        "<xf fontId=\"1\" applyFont=\"1\"/><xf fontId=\"2\" applyFont=\"1\"/>" +
        "<xf fontId=\"3\" fillId=\"2\" borderId=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\" wrapText=\"1\"/></xf>" +
        "<xf borderId=\"1\" applyBorder=\"1\"/><xf fillId=\"3\" borderId=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
        "<xf fontId=\"4\" borderId=\"1\" applyFont=\"1\" applyBorder=\"1\"/><xf fontId=\"4\" fillId=\"3\" borderId=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
        "<xf fontId=\"5\" borderId=\"1\" applyFont=\"1\" applyBorder=\"1\"/><xf fontId=\"5\" fillId=\"3\" borderId=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
        "<xf fontId=\"6\" borderId=\"1\" applyFont=\"1\" applyBorder=\"1\"/><xf fontId=\"6\" fillId=\"3\" borderId=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/></cellXfs></styleSheet>";

    /// <summary>
    /// A readable sheet: the rows above the table (title, then label/value pairs) are a heading block; the first row
    /// with three or more cells is the column header (coloured, filterable, frozen); the table is bordered and banded,
    /// results are coloured and columns sized to their content. Plain numbers are stored as numbers.
    /// </summary>
    private static byte[] Workbook(IReadOnlyList<string[]> rows,string sheetName)
    {
        using var output=new MemoryStream();
        using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)) {
            void Write(string name,string content) {using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(content);}
            Write("[Content_Types].xml","<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
            Write("_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            Write("xl/workbook.xml",new XElement(ns+"workbook",new XAttribute(XNamespace.Xmlns+"r",rel.NamespaceName),
                new XElement(ns+"sheets",new XElement(ns+"sheet",new XAttribute("name",sheetName),new XAttribute("sheetId",1),new XAttribute(rel+"id","rId1")))).ToString(SaveOptions.DisableFormatting));
            Write("xl/_rels/workbook.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
            Write("xl/styles.xml",Styles);
            var header=Enumerable.Range(0,rows.Count).FirstOrDefault(i=>rows[i].Length>=3,-1);
            var columns=Math.Max(1,rows.Count==0?1:rows.Max(x=>x.Length));
            int Style(int i,int j,string value)
            {
                if(header<0 || i<header) return i==0 && header>0 ? TitleStyle : j==0 && header>0 ? LabelStyle : 0;
                if(i==header) return HeaderStyle;
                var band=(i-header)%2==0?1:0;
                return (value switch { "Thành công"=>SuccessStyle, "Thất bại"=>FailureStyle, "Bị từ chối"=>DeniedStyle, _=>BodyStyle })+band;
            }
            XElement CellOf(int i,int j,string value)
            {
                var cell=new XElement(ns+"c",new XAttribute("r",Column(j)+(i+1).ToString(CultureInfo.InvariantCulture)),new XAttribute("s",Style(i,j,value)));
                if(i>header && System.Text.RegularExpressions.Regex.IsMatch(value,@"^-?\d{1,15}(\.\d+)?$")) cell.Add(new XElement(ns+"v",value));
                else cell.Add(new XAttribute("t","inlineStr"),new XElement(ns+"is",new XElement(ns+"t",new XAttribute(XNamespace.Xml+"space","preserve"),value)));
                return cell;
            }
            // Width from the table only, so a long heading value does not stretch its column.
            var widths=Enumerable.Range(0,columns).Select(j=>Math.Clamp(rows.Skip(Math.Max(header,0)).Select(x=>j<x.Length?x[j].Length:0).DefaultIfEmpty(0).Max()+3,10,60)).ToArray();
            var sheet=new XElement(ns+"worksheet");
            if(header>=0) sheet.Add(new XElement(ns+"sheetViews",new XElement(ns+"sheetView",new XAttribute("workbookViewId",0),
                new XElement(ns+"pane",new XAttribute("ySplit",header+1),new XAttribute("topLeftCell","A"+(header+2).ToString(CultureInfo.InvariantCulture)),new XAttribute("activePane","bottomLeft"),new XAttribute("state","frozen")))));
            sheet.Add(new XElement(ns+"cols",widths.Select((w,j)=>new XElement(ns+"col",new XAttribute("min",j+1),new XAttribute("max",j+1),new XAttribute("width",w),new XAttribute("customWidth",1)))));
            sheet.Add(new XElement(ns+"sheetData",rows.Select((row,i)=>new XElement(ns+"row",new XAttribute("r",i+1),
                i==header?new XAttribute("ht",22):null,i==header?new XAttribute("customHeight",1):null,row.Select((value,j)=>CellOf(i,j,value))))));
            if(header>=0 && rows.Count>header+1)
                sheet.Add(new XElement(ns+"autoFilter",new XAttribute("ref",$"A{header+1}:{Column(rows[header].Length-1)}{rows.Count}")));
            Write("xl/worksheets/sheet1.xml",sheet.ToString(SaveOptions.DisableFormatting));
        }
        return output.ToArray();
    }
    private static string Column(int i) { var value=""; do{value=(char)('A'+i%26)+value;i=i/26-1;}while(i>=0);return value; }
}
