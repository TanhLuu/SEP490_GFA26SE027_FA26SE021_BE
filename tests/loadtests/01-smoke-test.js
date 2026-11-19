import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS } from './config.js';

export const options = {
  vus: 3,
  duration: '15s',
  insecureSkipTLSVerify: true,
  thresholds: {
    http_req_duration: ['p(95)<400'],
    http_req_failed: ['rate<0.01'],
  },
};

const paramsWithExpected = (expectedList) => ({
  headers: DEFAULT_HEADERS,
  responseCallback: http.expectedStatuses(...expectedList),
});

export default function () {
  // 1. Kiểm tra Gateway phản hồi
  const resGateway = http.get(`${BASE_URL}/`, paramsWithExpected([200, 404]));
  check(resGateway, {
    'Gateway is alive': (r) => r.status === 404 || r.status === 200,
  });

  // 2. Kiểm tra Community Event Service qua Gateway
  const resCommunity = http.get(
    `${BASE_URL}/community-event/api/community/public/landing`,
    paramsWithExpected([200, 401])
  );
  check(resCommunity, {
    'Community service responded': (r) => r.status === 401 || r.status === 200,
  });

  // 3. Kiểm tra IAM Service qua Gateway
  const resIam = http.get(
    `${BASE_URL}/iam/api/auth/signing-keys`,
    paramsWithExpected([200, 401, 404])
  );
  check(resIam, {
    'IAM service responded': (r) => r.status === 200 || r.status === 401 || r.status === 404,
  });

  sleep(1);
}
