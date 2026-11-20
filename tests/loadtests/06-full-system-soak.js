throw new Error('Legacy AI/mixed workload is disabled: routes, authentication and business checks require migration. Use verified scenarios 01, 02, 03, 04 or 07.');
import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS } from './config.js';

// KỊCH BẢN TỔNG HỢP (MULTI-SCENARIO SOAK TEST)
// Chạy đồng thời cả 4 tác vụ với tỉ trọng người dùng phân bổ thực tế:
// - Luồng 1: Đọc tin tức / Xem bảng tin (Read heavy)
// - Luồng 2: Tra cứu đối tác B2B (Search)
// - Luồng 3: Điểm danh / Quét QR Sự kiện (Transaction)
// - Luồng 4: Hỏi đáp AI Knowledge Assistant (Heavy compute)
export const options = {
  tags: {
    testid: __ENV.TESTID || '06-full-system-soak',
  },
  scenarios: {
    community_readers: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '20s', target: 30 },
        { duration: '40s', target: 50 },
        { duration: '20s', target: 0 },
      ],
      exec: 'readNews',
    },
    b2b_explorers: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '20s', target: 20 },
        { duration: '40s', target: 30 },
        { duration: '20s', target: 0 },
      ],
      exec: 'exploreB2B',
    },
    event_attendees: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '20s', target: 15 },
        { duration: '40s', target: 25 },
        { duration: '20s', target: 0 },
      ],
      exec: 'checkInEvent',
    },
    ai_users: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '20s', target: 5 },
        { duration: '40s', target: 10 },
        { duration: '20s', target: 0 },
      ],
      exec: 'askAi',
    },
  },

  insecureSkipTLSVerify: true,
  thresholds: {
    'http_req_duration{scenario:community_readers}': ['p(95)<300'],
    'http_req_duration{scenario:b2b_explorers}': ['p(95)<500'],
    'http_req_duration{scenario:event_attendees}': ['p(95)<600'],
    'http_req_duration{scenario:ai_users}': ['p(95)<3500'],
    'http_req_failed': ['rate<0.02'],
  },
};

const defaultParams = (tag) => ({
  headers: DEFAULT_HEADERS,
  tags: { name: tag },
  responseCallback: http.expectedStatuses(200, 201, 400, 401, 404),
});

export function readNews() {
  const res = http.get(
    `${BASE_URL}/community-event/api/community/articles?page=1&pageSize=10`,
    defaultParams('Full_01_Articles')
  );
  check(res, { 'Articles ok': (r) => r.status < 500 });
  sleep(1);
}

export function exploreB2B() {
  const res = http.get(
    `${BASE_URL}/b2b-networking/api/b2b/companies?page=1&pageSize=20`,
    defaultParams('Full_02_B2B_Directory')
  );
  check(res, { 'B2B ok': (r) => r.status < 500 });
  sleep(1);
}

export function checkInEvent() {
  const payload = JSON.stringify({
    eventId: '00000000-0000-0000-0000-000000000001',
    token: `QR-FULL-TEST-${__VU}-${__ITER}`,
    scannedAt: new Date().toISOString(),
  });
  const res = http.post(
    `${BASE_URL}/community-event/api/community/events/check-in`,
    payload,
    defaultParams('Full_03_Event_CheckIn')
  );
  check(res, { 'CheckIn ok': (r) => r.status < 500 });
  sleep(1.5);
}

export function askAi() {
  const payload = JSON.stringify({
    question: 'Hội viên tham gia sự kiện có được mang theo cộng sự không?',
    conversationId: `conv-full-${__VU}`,
  });
  const res = http.post(
    `${BASE_URL}/platform-tenant/api/admin/platform/ai/chat`,
    payload,
    Object.assign({}, defaultParams('Full_04_AI_Chat'), { timeout: '15s' })
  );
  check(res, { 'AI ok': (r) => r.status < 500 });
  sleep(3);
}
