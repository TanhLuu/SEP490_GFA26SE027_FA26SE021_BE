export const BASE_URL = __ENV.BASE_URL || 'https://localhost:5000';
export const PROMETHEUS_RW = __ENV.PROMETHEUS_RW || 'http://localhost:9090/api/v1/write';

export const THRESHOLDS = {
  standard: {
    // Cam kết NFR: p95 < 500ms, p99 < 1000ms
    http_req_duration: ['p(95)<500', 'p(99)<1000'],
    http_req_failed: ['rate<0.01'], // Lỗi dưới 1%
  },
  ai: {
    // Tác vụ AI RAG Chatbot: p95 < 3500ms
    http_req_duration: ['p(95)<3500'],
    http_req_failed: ['rate<0.05'],
  },
  spike: {
    // Khi tải đột biến (Spike): chấp nhận p95 < 800ms
    http_req_duration: ['p(95)<800'],
    http_req_failed: ['rate<0.05'],
  },
};

export const DEFAULT_HEADERS = {
  'Content-Type': 'application/json',
  'Accept': 'application/json',
};
