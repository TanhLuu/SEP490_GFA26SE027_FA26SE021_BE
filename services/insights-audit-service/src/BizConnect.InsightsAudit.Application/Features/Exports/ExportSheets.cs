using System.Globalization;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.Time;

namespace BizConnect.InsightsAudit.Application.Features.Exports;

/// <summary>
/// The rows of an exported audit log or report, written for the people who open the file: a short heading block
/// (title, period, export time, row count), Vietnamese column names and labels, and Vietnam local times. Codes
/// without a label stay as they are; technical identifiers are kept in the last columns for tracing.
/// </summary>
public static class ExportSheets
{
    private const string Time = "dd/MM/yyyy HH:mm:ss";

    public static IReadOnlyList<string[]> Audit(IReadOnlyList<AuditEvent> events, DateTimeOffset start, DateTimeOffset end,
        DateTimeOffset exportedAt) =>
    [
        ["NHẬT KÝ HOẠT ĐỘNG"],
        ["Khoảng thời gian", Period(start, end)],
        ["Xuất lúc", Local(exportedAt)],
        ["Số sự kiện", events.Count.ToString(CultureInfo.InvariantCulture)],
        [],
        ["Thời gian", "Nhóm", "Hoạt động", "Đối tượng", "Người thực hiện", "Kết quả", "Mã đối tượng", "Mã người thực hiện", "Mã truy vết"],
        .. events.Select(x => new[]
        {
            Local(x.OccurredAt),
            Label(Categories, x.Category.ToString()),
            Action(x.Action),
            Label(Resources, x.ResourceType),
            Label(Actors, x.ActorType.ToString()),
            Label(Results, x.Result),
            x.ResourceId?.ToString() ?? "",
            x.ActorId?.ToString() ?? "",
            x.CorrelationId?.ToString() ?? ""
        })
    ];

    public static IReadOnlyList<string[]> Report(string family, PeriodFilter period, IReadOnlyList<MetricRow> metrics,
        DateTimeOffset exportedAt) =>
    [
        ["BÁO CÁO " + Label(Families, family).ToUpper(CultureInfo.GetCultureInfo("vi-VN"))],
        ["Kỳ báo cáo", Period(period.Start, period.End)],
        ["Xuất lúc", Local(exportedAt)],
        [],
        ["Chỉ số", "Giá trị", "Đơn vị", "Phân nhóm", "Cách tính", "Ghi nhận lúc"],
        .. metrics.Select(x => new[]
        {
            Label(Metrics, x.Code),
            // Plain digits so spreadsheets read the value as a number.
            x.Value.ToString(x.Value == decimal.Truncate(x.Value) ? "0" : "0.##", CultureInfo.InvariantCulture),
            Label(Units, x.Unit),
            x.DimensionLabel ?? Label(Dimensions, x.DimensionType.ToString()),
            Label(Semantics, x.Semantics),
            Local(x.CapturedAt)
        })
    ];

    private static string Local(DateTimeOffset instant) => VietnamTime.Local(instant).ToString(Time, CultureInfo.InvariantCulture);
    private static string Period(DateTimeOffset start, DateTimeOffset end) => $"{Local(start)} – {Local(end)}";
    private static string Label(IReadOnlyDictionary<string, string> labels, string code) => labels.GetValueOrDefault(code, code);

    /// <summary>A named action, else "Resource: status" for state changes such as Invoice_PAID.</summary>
    private static string Action(string code)
    {
        if (Actions.TryGetValue(code, out var label)) return label;
        var cut = code.IndexOf('_');
        return cut > 0 && Resources.TryGetValue(code[..cut], out var resource) && States.TryGetValue(code[(cut + 1)..], out var state)
            ? $"{resource}: {state}" : code;
    }

    private static readonly Dictionary<string, string> Categories = new()
    {
        ["SECURITY"] = "Bảo mật", ["BUSINESS"] = "Hoạt động nghiệp vụ", ["ADMIN"] = "Quản lý hệ thống và hiệp hội",
        ["PAYMENT"] = "Thanh toán", ["PRIVILEGED_ACCESS"] = "Truy cập bằng quyền quản trị"
    };
    private static readonly Dictionary<string, string> Results = new()
    {
        ["SUCCESS"] = "Thành công", ["FAILURE"] = "Thất bại", ["DENIED"] = "Bị từ chối"
    };
    private static readonly Dictionary<string, string> Actors = new()
    {
        ["ACCOUNT"] = "Tài khoản", ["SYSTEM"] = "Hệ thống", ["PROVIDER"] = "Dịch vụ tích hợp"
    };
    private static readonly Dictionary<string, string> Resources = new()
    {
        ["Account"] = "Tài khoản", ["ACCOUNT"] = "Tài khoản", ["AccountRoleAssignment"] = "Phân quyền tài khoản",
        ["Tenant"] = "Hiệp hội", ["Company"] = "Doanh nghiệp", ["Membership"] = "Hội viên", ["Invoice"] = "Hóa đơn",
        ["PayoutAccount"] = "Tài khoản nhận tiền", ["Connection"] = "Kết nối", ["Meeting"] = "Lịch hẹn",
        ["BusinessNeed"] = "Bài đăng B2B", ["Event"] = "Sự kiện", ["VotingSession"] = "Biểu quyết",
        ["ExportJob"] = "Yêu cầu xuất tệp", ["Insights"] = "Báo cáo và nhật ký",
        ["MeasurementUnit"] = "Đơn vị tính", ["ProductCategory"] = "Danh mục sản phẩm", ["Industry"] = "Ngành nghề",
        ["PlatformPlan"] = "Gói nền tảng", ["PlatformFeature"] = "Tính năng gói nền tảng", ["PlatformQuota"] = "Hạn mức gói nền tảng",
        ["AiProvider"] = "Nhà cung cấp AI", ["AiModel"] = "Mô hình AI", ["AiUsagePolicy"] = "Chính sách sử dụng AI",
        ["EngagementModel"] = "Mô hình phân loại hội viên", ["MembershipPackage"] = "Gói hội viên", ["Article"] = "Tin tức",
        ["EventRegistration"] = "Đăng ký sự kiện"
    };
    private static readonly Dictionary<string, string> States = new()
    {
        ["ACTIVE"] = "hoạt động", ["PENDING"] = "chờ xử lý", ["PROVISIONING"] = "đang khởi tạo", ["SUSPENDED"] = "tạm đình chỉ",
        ["CLOSING"] = "đang đóng", ["CLOSED"] = "đã đóng", ["EXPIRED"] = "hết hạn", ["PENDING_PAYMENT"] = "chờ thanh toán",
        ["DRAFT"] = "nháp", ["ISSUED"] = "đã phát hành", ["PAID"] = "đã thanh toán", ["VOID"] = "đã hủy",
        ["CANCELLED"] = "đã hủy", ["CONNECTED"] = "đã kết nối", ["BLOCKED"] = "đã chặn", ["DECLINED"] = "bị từ chối",
        ["CONFIRMED"] = "đã xác nhận", ["SUBMITTED"] = "đã gửi duyệt", ["APPROVED"] = "đã duyệt", ["REJECTED"] = "bị từ chối",
        ["WITHDRAWN"] = "đã rút", ["LOCKED"] = "đã khóa", ["UNLOCKED"] = "đã mở khóa",
        ["CREATED"] = "thêm mới", ["UPDATED"] = "cập nhật", ["DELETED"] = "xóa"
    };
    private static readonly Dictionary<string, string> Actions = new()
    {
        // Security (IAM)
        ["AccountRegistered"] = "Tạo tài khoản", ["AccountEmailVerified"] = "Xác minh email",
        ["AccountLoggedIn"] = "Đăng nhập", ["LOGIN_FAILED"] = "Đăng nhập thất bại",
        ["AccountLocked"] = "Khóa tài khoản", ["AccountUnlocked"] = "Mở khóa tài khoản",
        ["AccountTemporarilyLocked"] = "Khóa tạm thời do đăng nhập sai", ["AccountSuspended"] = "Tạm ngưng tài khoản",
        ["AccountDeactivated"] = "Vô hiệu hóa tài khoản", ["AccountReactivated"] = "Kích hoạt lại tài khoản",
        ["PasswordChanged"] = "Đổi mật khẩu", ["PasswordResetRequested"] = "Yêu cầu đặt lại mật khẩu",
        ["PasswordResetCompleted"] = "Đặt lại mật khẩu", ["MfaEnabled"] = "Bật xác thực hai lớp",
        ["MfaDisabled"] = "Tắt xác thực hai lớp", ["MfaResetCompleted"] = "Đặt lại xác thực hai lớp",
        ["MfaMandatoryEnrollmentCompleted"] = "Hoàn tất xác thực hai lớp bắt buộc",
        ["MfaRecoveryCodeUsed"] = "Dùng mã khôi phục xác thực hai lớp", ["MfaRecoveryCodesRegenerated"] = "Tạo lại mã khôi phục",
        ["AllSessionsRevoked"] = "Đăng xuất mọi thiết bị", ["SessionRevoked"] = "Kết thúc một phiên đăng nhập",
        ["DeviceRevoked"] = "Gỡ một thiết bị", ["RefreshTokenReuseDetected"] = "Phát hiện dùng lại phiên cũ",
        ["SystemRoleAssignmentGranted"] = "Cấp vai trò hệ thống", ["SystemRoleAssignmentRevoked"] = "Thu hồi vai trò hệ thống",
        ["RoleAssignmentGranted"] = "Cấp vai trò", ["RoleAssignmentRevoked"] = "Thu hồi vai trò",
        ["SuperAdminBootstrapped"] = "Khởi tạo tài khoản quản trị nền tảng",
        // Associations and administration
        ["TENANT_CREATED"] = "Tạo hiệp hội", ["Tenant_PENDING"] = "Hiệp hội chờ duyệt",
        ["Tenant_PROVISIONING"] = "Đang khởi tạo hiệp hội", ["Tenant_ACTIVE"] = "Hiệp hội chuyển sang hoạt động",
        ["Tenant_PENDING_PAYMENT"] = "Hiệp hội chờ thanh toán", ["Tenant_EXPIRED"] = "Hiệp hội hết kỳ đăng ký",
        ["Tenant_SUSPENDED"] = "Tạm đình chỉ hiệp hội", ["Tenant_CLOSING"] = "Bắt đầu đóng hiệp hội",
        ["Tenant_CLOSED"] = "Đóng hiệp hội", ["PayoutAccount_SUBMITTED"] = "Gửi tài khoản nhận tiền để duyệt",
        ["PayoutAccount_APPROVED"] = "Duyệt tài khoản nhận tiền", ["PayoutAccount_REJECTED"] = "Từ chối tài khoản nhận tiền",
        ["PayoutAccount_WITHDRAWN"] = "Rút yêu cầu tài khoản nhận tiền", ["PayoutAccount_LOCKED"] = "Khóa tài khoản nhận tiền",
        ["PayoutAccount_UNLOCKED"] = "Mở khóa tài khoản nhận tiền",
        ["AUDIT_SEARCH"] = "Truy cập nhật ký hiệp hội bằng quyền quản trị nền tảng",
        ["REPORT_EXPORT_REQUEST"] = "Yêu cầu xuất báo cáo", ["AUDIT_EXPORT_REQUEST"] = "Yêu cầu xuất nhật ký",
        // Business: companies, memberships, B2B and community
        ["BUSINESS_REGISTRATION_APPROVED"] = "Duyệt đăng ký doanh nghiệp", ["MEMBERSHIP_APPROVED"] = "Duyệt hội viên",
        ["ACTIVATED"] = "Kích hoạt hội viên", ["APPROVED_PENDING_FEE"] = "Chấp nhận gia nhập, chờ mua gói",
        ["PACKAGE_PAID"] = "Đã thanh toán gói", ["PACKAGE_TERM_STARTED"] = "Bắt đầu kỳ gói đã trả trước",
        ["PACKAGE_APPLIED_IMMEDIATELY"] = "Áp dụng gói ngay, kết thúc sớm kỳ cũ", ["PACKAGE_VOID"] = "Hủy yêu cầu mua hoặc gia hạn gói",
        ["PACKAGE_TERM_ENDED"] = "Kỳ gói kết thúc", ["SUSPENDED"] = "Tạm ngưng hội viên", ["RESTORED"] = "Khôi phục hội viên",
        ["TERMINATED"] = "Chấm dứt tư cách hội viên", ["LEFT"] = "Doanh nghiệp rời hiệp hội", ["UNIT_LEFT"] = "Doanh nghiệp rời hiệp hội",
        ["LEGACY_REQUEST_ARCHIVED"] = "Lưu trữ yêu cầu cũ",
        ["Connection_PENDING"] = "Gửi lời mời kết nối", ["Connection_CONNECTED"] = "Chấp nhận kết nối",
        ["Connection_CANCELLED"] = "Hủy lời mời kết nối", ["Connection_DECLINED"] = "Từ chối lời mời kết nối",
        ["Connection_CLOSED"] = "Kết thúc kết nối", ["Connection_BLOCKED"] = "Chặn doanh nghiệp",
        ["Meeting_CONFIRMED"] = "Xác nhận lịch hẹn", ["Meeting_CANCELLED"] = "Hủy lịch hẹn",
        ["Attendance_REVOKED"] = "Hủy điểm danh thủ công",
        ["EventCreated"] = "Tạo sự kiện", ["AttendanceRecorded"] = "Ghi nhận tham dự sự kiện", ["VOTING_OPENED"] = "Mở biểu quyết",
        // Shared catalogues and platform settings (Super Admin)
        ["MeasurementUnit_CREATED"] = "Thêm đơn vị tính", ["MeasurementUnit_UPDATED"] = "Sửa đơn vị tính", ["MeasurementUnit_DELETED"] = "Xóa đơn vị tính",
        ["ProductCategory_CREATED"] = "Thêm danh mục sản phẩm", ["ProductCategory_UPDATED"] = "Sửa danh mục sản phẩm", ["ProductCategory_DELETED"] = "Xóa danh mục sản phẩm",
        ["Industry_CREATED"] = "Thêm ngành nghề", ["Industry_UPDATED"] = "Sửa ngành nghề", ["Industry_DELETED"] = "Xóa ngành nghề",
        ["PlatformPlan_CREATED"] = "Tạo gói nền tảng", ["PlatformPlan_UPDATED"] = "Sửa gói nền tảng",
        ["PlatformFeature_CREATED"] = "Thêm tính năng gói nền tảng", ["PlatformFeature_UPDATED"] = "Sửa tính năng gói nền tảng", ["PlatformFeature_DELETED"] = "Xóa tính năng gói nền tảng",
        ["PlatformQuota_CREATED"] = "Thêm hạn mức gói nền tảng", ["PlatformQuota_UPDATED"] = "Sửa hạn mức gói nền tảng", ["PlatformQuota_DELETED"] = "Xóa hạn mức gói nền tảng",
        ["AiProvider_UPDATED"] = "Lưu nhà cung cấp AI", ["AiProvider_DELETED"] = "Xóa nhà cung cấp AI",
        ["AiModel_UPDATED"] = "Lưu mô hình AI", ["AiModel_DELETED"] = "Xóa mô hình AI", ["AiUsagePolicy_UPDATED"] = "Sửa chính sách sử dụng AI",
        ["EngagementModel_TRAINED"] = "Huấn luyện mô hình phân loại hội viên", ["EngagementModel_ACTIVATED"] = "Kích hoạt mô hình phân loại hội viên",
        ["EngagementModel_THRESHOLD_CHANGED"] = "Đổi ngưỡng mô hình phân loại hội viên",
        // Association settings and news (Association Admin)
        ["MembershipPackage_CREATED"] = "Tạo gói hội viên", ["MembershipPackage_UPDATED"] = "Sửa gói hội viên",
        ["MembershipPackage_ACTIVATED"] = "Mở bán gói hội viên", ["MembershipPackage_DEACTIVATED"] = "Ngừng bán gói hội viên",
        ["Article_PUBLISHED"] = "Xuất bản tin tức", ["Article_ARCHIVED"] = "Lưu trữ tin tức", ["Article_RESTORED"] = "Khôi phục tin tức",
        ["Article_DELETED"] = "Xóa vĩnh viễn tin tức", ["Article_DUPLICATED"] = "Tạo bản sao tin tức",
        ["EventFeeRefund_RECORDED"] = "Ghi nhận đã hoàn phí sự kiện", ["EventFeeRefund_REVOKED"] = "Bỏ ghi nhận hoàn phí sự kiện",
        ["EventFeeRefund_RECORDED_BY_PLATFORM"] = "Nền tảng ghi nhận đã hoàn phí sự kiện thay hiệp hội",
        ["Event_CANCELLED_BY_PLATFORM"] = "Nền tảng hủy sự kiện thay hiệp hội",
        ["Event_OUTCOME_PENDING"] = "Sự kiện chờ xác nhận đã tổ chức hay chưa", ["Event_CONFIRMED_HELD"] = "Xác nhận sự kiện đã tổ chức",
        // Payments
        ["Invoice_DRAFT"] = "Tạo hóa đơn nháp", ["Invoice_ISSUED"] = "Phát hành hóa đơn",
        ["Invoice_PAID"] = "Hóa đơn được thanh toán", ["Invoice_VOID"] = "Hủy hóa đơn"
    };
    private static readonly Dictionary<string, string> Families = new()
    {
        ["MEMBERSHIP"] = "Hội viên", ["TRADE_PROMOTION"] = "Xúc tiến thương mại (B2B)", ["PAYMENT"] = "Thanh toán"
    };
    private static readonly Dictionary<string, string> Metrics = new()
    {
        ["MEMBERSHIP_ACTIVE"] = "Hội viên đang hoạt động", ["MEMBERSHIP_SUSPENDED"] = "Hội viên tạm ngưng",
        ["MEMBERSHIP_CREATED"] = "Quan hệ hội viên tạo trong kỳ", ["BUSINESS_NEEDS"] = "Bài đăng B2B",
        ["CONNECTIONS"] = "Kết nối doanh nghiệp", ["MEETINGS"] = "Lịch hẹn", ["INVOICE_PAID"] = "Hóa đơn đã thanh toán",
        ["INVOICE_UNPAID"] = "Hóa đơn chưa thanh toán", ["PAYMENT_COLLECTED"] = "Tổng thu thành công (gộp, không phải doanh thu)"
    };
    private static readonly Dictionary<string, string> Units = new() { ["COUNT"] = "Số lượng", ["AMOUNT"] = "VNĐ" };
    private static readonly Dictionary<string, string> Dimensions = new()
    {
        ["NONE"] = "Toàn hiệp hội", ["PACKAGE"] = "Theo gói hội viên", ["INDUSTRY"] = "Theo ngành nghề"
    };
    private static readonly Dictionary<string, string> Semantics = new()
    {
        ["CURRENT_STATE_AT_CAPTURE"] = "Trạng thái tại thời điểm ghi nhận gần nhất", ["CREATED_IN_PERIOD"] = "Phát sinh trong kỳ",
        ["RECORDED_IN_PERIOD"] = "Ghi nhận trong kỳ",
        ["SUCCEEDED_IN_PERIOD_GROSS_NOT_REVENUE"] = "Thanh toán thành công trong kỳ (gộp, không phải doanh thu)"
    };
}
