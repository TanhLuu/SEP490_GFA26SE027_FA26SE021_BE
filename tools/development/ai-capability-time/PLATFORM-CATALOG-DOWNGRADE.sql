-- Metadata rollback only. No changes to purchased allowances, features, price or terms.
BEGIN;
UPDATE public.feature_definitions SET name='Xúc tiến và kết nối B2B',description='Nhu cầu, cơ hội thương mại, gợi ý đối tác, giới thiệu/kết nối, chat, lịch hẹn, danh thiếp QR và kết quả hợp tác.' WHERE code='B2B_NETWORKING';
UPDATE public.feature_definitions SET name='Phân tích nâng cao',description='Dashboard, báo cáo tổng hợp và phân tích mức độ tham gia hội viên.' WHERE code='ADVANCED_ANALYTICS';
UPDATE public.feature_definitions SET name='Trợ lý AI',description='Cho phép thực thi AI bằng model và hạn mức token của gói.' WHERE code='AI_ACCESS';
UPDATE public.feature_definitions SET name='Xuất báo cáo',description='Xuất và tải báo cáo CSV, Excel, PDF; vẫn yêu cầu quyền đọc dữ liệu tương ứng.' WHERE code='REPORT_EXPORT';
UPDATE public.quota_definitions SET name='Lượt AI phân tích của hiệp hội/tháng',description='0 = tắt.' WHERE code='AI_ANALYSES_PER_MONTH';
COMMIT;
