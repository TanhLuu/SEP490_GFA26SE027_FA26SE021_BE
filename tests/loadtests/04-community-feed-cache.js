import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS } from './config.js';

// Kịch bản HIGH-THROUGHPUT TEST: 100 VU cùng truy cập đọc bản tin hiệp hội (kiểm tra Cache Redis)
export const options = {
  stages: [
    { duration: '15s', target: 50 },  // 15s đầu: 50 VU
    { duration: '45s', target: 100 }, // Đỉnh tải: 100 VU
    { duration: '30s', target: 100 }, // Duy trì 100 VU
    { duration: '15s', target: 0 },   // Hạ tải
  ],
  insecureSkipTLSVerify: true,
  thresholds: {
    http_req_duration: ['p(95)<300', 'p(99)<500'],
    http_req_failed: ['rate<0.01'],
  },
};

export default function () {
  const res = http.get(`${BASE_URL}/community-event/api/community/articles?page=1&pageSize=10`, {
    headers: DEFAULT_HEADERS,
    tags: { name: '04_Community_Articles_Feed' },
    responseCallback: http.expectedStatuses(200, 401, 404),
  });

  check(res, {
    'Articles status < 500': (r) => r.status < 500,
  });

  sleep(0.5);
}
