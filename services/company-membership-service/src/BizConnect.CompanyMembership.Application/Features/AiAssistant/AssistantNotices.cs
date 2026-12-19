namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;

/// <summary>Fixed wording of the association AI assistant: the note sent with every answer, and the reply
/// when the association's documents hold nothing on the question.</summary>
public static class AssistantNotices
{
    public const string Disclaimer = "Thông tin do trợ lý AI cung cấp chỉ để tham khảo, không phải tư vấn pháp lý. Vui lòng đối chiếu tài liệu chính thức và liên hệ hiệp hội khi cần xác nhận.";
    public const string NoEvidence = "Không tìm thấy thông tin phù hợp trong tài liệu của hiệp hội. Vui lòng liên hệ hiệp hội để được hướng dẫn.";
}
