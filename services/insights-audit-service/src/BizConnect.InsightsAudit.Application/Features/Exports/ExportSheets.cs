using System.Globalization;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.Time;

namespace BizConnect.InsightsAudit.Application.Features.Exports;

/// <summary>
/// The rows of an exported audit log, written for the people who open the file: a short heading block
/// (title, period, export time, row count), Vietnamese column names and labels, and Vietnam local times. Codes
/// without a label stay as they are; technical identifiers are kept in the last columns for tracing.
/// </summary>
public static class ExportSheets
{
    private const string Time = "dd/MM/yyyy HH:mm:ss";

    public static IReadOnlyList<string[]> Audit(IReadOnlyList<AuditEvent> events, DateTimeOffset start, DateTimeOffset end,
        DateTimeOffset exportedAt, AuditNames names)
    {
        // Only the platform-wide log mixes associations; one association's own file does not repeat its name.
        var platform = names.Associations is not null;
        string[] Row(string association, params string[] cells) => platform ? [cells[0], association, .. cells[1..]] : cells;
        return
    [
        ["NHẬT KÝ HOẠT ĐỘNG"],
        ["Khoảng thời gian", Period(start, end)],
        ["Xuất lúc", Local(exportedAt)],
        ["Số sự kiện", events.Count.ToString(CultureInfo.InvariantCulture)],
        [],
        Row("Hiệp hội", "Thời gian", "Nhóm", "Hoạt động", "Đối tượng", "Người thực hiện", "Kết quả", "Mã đối tượng", "Mã người thực hiện", "Mã truy vết"),
        .. events.Select(x => Row(names.Association(x),
            Local(x.OccurredAt),
            AuditLabels.Category(x.Category),
            AuditLabels.Action(x.Action),
            AuditLabels.Resource(x.ResourceType),
            names.Person(x),
            AuditLabels.Result(x.Result),
            x.ResourceId?.ToString() ?? "",
            x.ActorId?.ToString() ?? "",
            x.CorrelationId?.ToString() ?? ""))
    ];
    }

    private static string Local(DateTimeOffset instant) => VietnamTime.Local(instant).ToString(Time, CultureInfo.InvariantCulture);
    private static string Period(DateTimeOffset start, DateTimeOffset end) => $"{Local(start)} – {Local(end)}";
}
