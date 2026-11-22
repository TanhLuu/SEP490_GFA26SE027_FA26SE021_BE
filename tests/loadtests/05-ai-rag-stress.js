throw new Error('Legacy AI/mixed workload is disabled: routes, authentication and business checks require migration. Use verified scenarios 01, 02, 03, 04 or 07.');
import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS, THRESHOLDS } from './config.js';

// Kịch bản AI RAG STRESS TEST: Đo độ trễ tính toán của mô hình LLM + Vector Database khi có nhiều câu hỏi cùng lúc
export const options = {
  tags: {
    testid: __ENV.TESTID || '05-ai-rag-stress',
  },
  stages: [
    { duration: '15s', target: 5 },  // 5 người hỏi đồng thời
    { duration: '30s', target: 15 }, // 15 người hỏi đồng thời
    { duration: '30s', target: 20 }, // 20 người hỏi đồng thời
    { duration: '15s', target: 0 },  // Kết thúc
  ],
  insecureSkipTLSVerify: true,
  thresholds: THRESHOLDS.ai,
};

const SAMPLE_QUESTIONS = [
  'Quy trình nạp hồ sơ gia nhập hiệp hội như thế nào?',
  'Quyền lợi của hội viên hạng Vàng (Gold Member) là gì?',
  'Chính sách biểu quyết trong kỳ đại hội năm nay quy định ra sao?',
  'Thời hạn nộp niên liễm hiệp hội là khi nào?',
  'Làm thế nào để đăng ký gian hàng tại hội chợ xúc tiến thương mại?',
];

export default function () {
  const question = SAMPLE_QUESTIONS[Math.floor(Math.random() * SAMPLE_QUESTIONS.length)];

  const chatPayload = JSON.stringify({
    question: question,
    conversationId: `sim-conv-${__VU}`,
    stream: false,
  });

  const res = http.post(`${BASE_URL}/platform-tenant/api/admin/platform/ai/chat`, chatPayload, {
    headers: Object.assign({}, DEFAULT_HEADERS, {
      'Authorization': 'Bearer SIMULATED_TOKEN',
    }),
    tags: { name: '05_AI_RAG_Chat' },
    timeout: '15s',
    responseCallback: http.expectedStatuses(200, 400, 401, 404),
  });

  check(res, {
    'AI responded (status < 500)': (r) => r.status < 500,
  });

  sleep(2);
}
