# Phản hồi chi tiết khảo sát không ẩn danh

Gateway: `GET /community-event/api/tenants/{tenantId}/surveys/{surveyId}/responses?page=1&pageSize=20`.

Chỉ AA/Staff có `COMMUNITY_SURVEY_READ` đúng tenant. Đây là API đọc lịch sử, không yêu cầu mua lại quyền lợi SURVEYS. Kiểm tra survey thuộc tenant và không ẩn danh trước khi đọc; khảo sát ẩn danh trả 403 `SURVEY_ANONYMOUS_RESPONSES`, sai survey/tenant trả 404 sau kiểm tra quyền. Không thay API tổng hợp hoặc text-answers cũ.

Response: `{items:[{responseId,accountId,companyId,submittedAt,companyName,accountName,answers:[{questionId,textValue,numberValue,optionIds}]}],totalCount,page,pageSize}`.

IDs là UUID; submittedAt là UTC; các trường tên, accountId/companyId lịch sử và giá trị text/number có thể null. Danh sách optionIds luôn có. Sắp theo submittedAt giảm dần rồi responseId; phân trang trước khi lấy câu trả lời. Tên lấy qua participant directory hiện có, chỉ trong các doanh nghiệp của trang và đúng hiệp hội. AccountName phải khớp cả company/account đã gửi, không gán tên chủ mới cho phản hồi cũ. Directory lỗi thì giữ phản hồi với tên null; không suy đoán tên từ mã.

Không trả danh tính hoặc timestamp/responseId của khảo sát ẩn danh qua API mới, kể cả dữ liệu cũ có trường danh tính. Không nối bảng participation để suy người trả lời. Chế độ khảo sát chỉ sửa khi DRAFT. Không thay schema hoặc dữ liệu đã gửi.
