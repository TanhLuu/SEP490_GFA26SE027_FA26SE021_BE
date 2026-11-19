import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS, THRESHOLDS } from './config.js';

// Kịch bản SPIKE TEST: Mô phỏng 120 hội viên cùng quét QR check-in giờ khai mạc
export const options = {
  stages: [
    { duration: '10s', target: 20 },  // Chuẩn bị vào sự kiện: 20 VU
    { duration: '20s', target: 120 }, // BẮT ĐẦU ĐIỂM DANH: Đột biến nhảy vọt lên 120 VU (Spike)
    { duration: '30s', target: 120 }, // Duy trì đỉnh tải điểm danh trong 30 giây
    { duration: '15s', target: 20 },  // Hết giờ điểm danh: hạ về 20 VU
    { duration: '10s', target: 0 },   // Kết thúc
  ],
  insecureSkipTLSVerify: true,
  thresholds: THRESHOLDS.spike,
};

export default function () {
  const checkInPayload = JSON.stringify({
    eventId: '00000000-0000-0000-0000-000000000001',
    token: `QR-TOKEN-SIMULATED-${__VU}-${__ITER}`,
    scannedAt: new Date().toISOString(),
  });

  const params = {
    headers: Object.assign({}, DEFAULT_HEADERS, {
      'Authorization': 'Bearer SIMULATED_TOKEN',
    }),
    tags: { name: '02_Event_QR_CheckIn' },
    responseCallback: http.expectedStatuses(200, 201, 400, 401, 404),
  };

  const res = http.post(`${BASE_URL}/community-event/api/community/events/check-in`, checkInPayload, params);

  check(res, {
    'Check-in processed (not 5xx)': (r) => r.status < 500,
  });

  sleep(Math.random() * 1 + 0.5);
}
