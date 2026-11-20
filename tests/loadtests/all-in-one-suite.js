throw new Error('Legacy AI/mixed workload is disabled: routes, authentication and business checks require migration. Use verified scenarios 01, 02, 03, 04 or 07.');
import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS } from './config.js';

// ============================================================================
// BIZCONNECT MASTER TEST SUITE (TỔNG HỢP CẢ 6 BÀI TEST CHUNG 1 TASK DUY NHẤT)
// ============================================================================
// k6 sẽ chạy tuần tự cả 6 kịch bản nối tiếp nhau.
// Trên Grafana bạn sẽ thấy 6 ngọn sóng biểu đồ liên tiếp tương ứng với 6 bài test!
// ============================================================================

export const options = {
  tags: {
    testid: __ENV.TESTID || 'all-in-one-suite',
  },
  scenarios: {
    // -------------------------------------------------------------
    // KỊCH BẢN 1: Smoke Test (0s -> 15s)
    // -------------------------------------------------------------
    scenario_1_smoke: {
      executor: 'constant-vus',
      vus: 3,
      duration: '15s',
      startTime: '0s',
      exec: 'runSmoke',
    },

    // -------------------------------------------------------------
    // KỊCH BẢN 2: Spike Test Quét mã QR Sự kiện (20s -> 55s)
    // -------------------------------------------------------------
    scenario_2_qr_spike: {
      executor: 'ramping-vus',
      startVUs: 10,
      stages: [
        { duration: '10s', target: 120 }, // Nhảy vọt lên 120 VU (Spike)
        { duration: '15s', target: 120 }, // Giữ đỉnh
        { duration: '10s', target: 0 },   // Hạ tải
      ],
      startTime: '20s',
      exec: 'runQrSpike',
    },

    // -------------------------------------------------------------
    // KỊCH BẢN 3: Load Test Danh bạ & Cung-Cầu B2B (1m -> 1m40s)
    // -------------------------------------------------------------
    scenario_3_b2b_load: {
      executor: 'ramping-vus',
      startVUs: 10,
      stages: [
        { duration: '10s', target: 60 },
        { duration: '20s', target: 60 },
        { duration: '10s', target: 0 },
      ],
      startTime: '60s',
      exec: 'runB2BLoad',
    },

    // -------------------------------------------------------------
    // KỊCH BẢN 4: High-Throughput Bản tin Redis Cache (1m45s -> 2m25s)
    // -------------------------------------------------------------
    scenario_4_cache_read: {
      executor: 'ramping-vus',
      startVUs: 20,
      stages: [
        { duration: '10s', target: 100 }, // Đẩy lên 100 VU
        { duration: '20s', target: 100 },
        { duration: '10s', target: 0 },
      ],
      startTime: '105s',
      exec: 'runCacheRead',
    },

    // -------------------------------------------------------------
    // KỊCH BẢN 5: Stress Test Trợ lý AI RAG (2m30s -> 3m10s)
    // -------------------------------------------------------------
    scenario_5_ai_rag: {
      executor: 'ramping-vus',
      startVUs: 5,
      stages: [
        { duration: '10s', target: 20 },
        { duration: '20s', target: 20 },
        { duration: '10s', target: 0 },
      ],
      startTime: '150s',
      exec: 'runAiRag',
    },

    // -------------------------------------------------------------
    // KỊCH BẢN 6: Full Multi-Scenario Mix Tổng lực (3m15s -> 4m15s)
    // -------------------------------------------------------------
    scenario_6_full_mix: {
      executor: 'ramping-vus',
      startVUs: 10,
      stages: [
        { duration: '15s', target: 80 },
        { duration: '30s', target: 80 },
        { duration: '15s', target: 0 },
      ],
      startTime: '195s',
      exec: 'runFullMix',
    },
  },

  insecureSkipTLSVerify: true,

  // Ngưỡng cam kết SLA (Thresholds) cho từng kịch bản trong báo cáo
  thresholds: {
    'http_req_duration{scenario:scenario_1_smoke}': ['p(95)<400'],
    'http_req_duration{scenario:scenario_2_qr_spike}': ['p(95)<800'],
    'http_req_duration{scenario:scenario_3_b2b_load}': ['p(95)<500'],
    'http_req_duration{scenario:scenario_4_cache_read}': ['p(95)<300'],
    'http_req_duration{scenario:scenario_5_ai_rag}': ['p(95)<3500'],
    'http_req_duration{scenario:scenario_6_full_mix}': ['p(95)<600'],
    'http_req_failed': ['rate<0.05'],
  },
};

const defaultParams = (tag) => ({
  headers: DEFAULT_HEADERS,
  tags: { name: tag },
  responseCallback: http.expectedStatuses(200, 201, 400, 401, 404),
});

// --- Hàm thực thi kịch bản 1: Smoke ---
export function runSmoke() {
  const res = http.get(`${BASE_URL}/`, defaultParams('01_Smoke_Gateway'));
  check(res, { 'Smoke Gateway Alive': (r) => r.status < 500 });
  sleep(1);
}

// --- Hàm thực thi kịch bản 2: QR Spike ---
export function runQrSpike() {
  const payload = JSON.stringify({
    eventId: '00000000-0000-0000-0000-000000000001',
    token: `QR-ALL-IN-ONE-${__VU}-${__ITER}`,
    scannedAt: new Date().toISOString(),
  });
  const res = http.post(
    `${BASE_URL}/community-event/api/community/events/check-in`,
    payload,
    defaultParams('02_QR_Spike_CheckIn')
  );
  check(res, { 'QR CheckIn Processed': (r) => r.status < 500 });
  sleep(Math.random() * 0.8 + 0.2);
}

// --- Hàm thực thi kịch bản 3: B2B Search ---
export function runB2BLoad() {
  const industries = ['CONSTRUCTION', 'TECHNOLOGY', 'LOGISTICS', 'FOOD_BEVERAGE'];
  const ind = industries[Math.floor(Math.random() * industries.length)];
  const res = http.get(
    `${BASE_URL}/b2b-networking/api/b2b/companies?industry=${ind}&page=1&pageSize=20`,
    defaultParams('03_B2B_Directory_Search')
  );
  check(res, { 'B2B Directory Responded': (r) => r.status < 500 });
  sleep(1);
}

// --- Hàm thực thi kịch bản 4: Cache Read ---
export function runCacheRead() {
  const res = http.get(
    `${BASE_URL}/community-event/api/community/articles?page=1&pageSize=10`,
    defaultParams('04_Redis_Cache_News')
  );
  check(res, { 'Cache News Responded': (r) => r.status < 500 });
  sleep(0.4);
}

// --- Hàm thực thi kịch bản 5: AI RAG ---
export function runAiRag() {
  const payload = JSON.stringify({
    question: 'Điều kiện và quyền lợi xét duyệt hội viên Kim Cương là gì?',
    conversationId: `conv-master-${__VU}`,
  });
  const res = http.post(
    `${BASE_URL}/platform-tenant/api/admin/platform/ai/chat`,
    payload,
    Object.assign({}, defaultParams('05_AI_RAG_Query'), { timeout: '15s' })
  );
  check(res, { 'AI Service Responded': (r) => r.status < 500 });
  sleep(2);
}

// --- Hàm thực thi kịch bản 6: Full Mix ---
export function runFullMix() {
  const r = Math.random();
  if (r < 0.4) {
    runCacheRead();
  } else if (r < 0.7) {
    runB2BLoad();
  } else if (r < 0.9) {
    runQrSpike();
  } else {
    runAiRag();
  }
}
