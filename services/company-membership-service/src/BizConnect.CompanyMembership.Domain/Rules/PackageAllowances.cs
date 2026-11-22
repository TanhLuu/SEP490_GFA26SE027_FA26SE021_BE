
namespace BizConnect.CompanyMembership.Domain.Rules;

public static class PackageAllowances
{
    public const string AiQuestions = "AI_ASSISTANT_QUESTION";
    public const string Connections = "B2B_CONNECTION_REQUEST";
    public const string Meetings = "B2B_MEETING_REQUEST";
    public const string OpenNeeds = "B2B_ACTIVE_BUSINESS_NEED";
    public static IReadOnlyList<PackageAllowanceRule> Rules { get; } = Array.AsReadOnly(new[]
    {
        new PackageAllowanceRule(OpenNeeds,"maxOpenBusinessNeeds","Bài đăng B2B đang mở",
            "Số bài được mở cùng lúc. Đóng hoặc hết hạn bài sẽ trả lại suất.","bài",true,"b2b-networking-service"),
        new PackageAllowanceRule(Connections,"connectionRequestsPerMonth","Yêu cầu kết nối mỗi tháng",
            "Số yêu cầu kết nối mới được gửi trong tháng.","lượt",false,"b2b-networking-service"),
        new PackageAllowanceRule(Meetings,"meetingRequestsPerMonth","Yêu cầu lịch hẹn mỗi tháng",
            "Số yêu cầu lịch hẹn mới được tạo trong tháng.","lượt",false,"b2b-networking-service"),
        new PackageAllowanceRule(AiQuestions,"aiQuestionsPerMonth","Câu hỏi AI mỗi tháng",
            "Lượt hỏi được trả lời thành công. Lỗi, hủy hoặc không có thông tin trả lời không tính lượt.","câu hỏi",false,"company-membership-service")
    });
    public static PackageAllowanceRule? Find(string code) => Rules.SingleOrDefault(rule => rule.Code == code);
}
