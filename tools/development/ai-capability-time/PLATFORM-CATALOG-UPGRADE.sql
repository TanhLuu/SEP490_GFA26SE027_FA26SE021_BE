-- REVIEW ONLY: NOT APPLIED. Metadata only; purchased limits, features, prices and terms stay unchanged.
BEGIN;
UPDATE public.feature_definitions SET name='Trợ lý AI',description='Chatbox tư vấn cho hội viên từ tài liệu và thông tin của hiệp hội.' WHERE code='AI_ACCESS';
UPDATE public.quota_definitions SET name='Lượt AI giải thích của hiệp hội/tháng',description='Chỉ AI giải thích thành công mới tính lượt. Tính điểm quy tắc/ML không tiêu lượt. 0 = tắt AI giải thích.' WHERE code='AI_ANALYSES_PER_MONTH';
UPDATE public.feature_definitions SET name='Xúc tiến và kết nối B2B',description='Bài đăng, kết nối và matching AI đối tác; không giới hạn tổng lượt matching, vẫn kiểm soát tần suất và tải.' WHERE code='B2B_NETWORKING';
UPDATE public.feature_definitions SET name='Phân tích nâng cao',description='Dashboard, báo cáo và tính điểm mức độ tham gia; cấu hình riêng lượt AI giải thích cho hiệp hội.' WHERE code='ADVANCED_ANALYTICS';
UPDATE public.feature_definitions SET name='Xuất báo cáo',description='Xuất và tải báo cáo CSV, Excel, PDF; vẫn yêu cầu quyền đọc dữ liệu tương ứng.' WHERE code='REPORT_EXPORT';
COMMIT;
