import http from 'k6/http';
import { check, sleep } from 'k6';
import { BASE_URL, DEFAULT_HEADERS, THRESHOLDS } from './config.js';

// Kịch bản LOAD TEST: 60 doanh nghiệp liên tục tra cứu tìm kiếm đối tác cung - cầu B2B
export const options = {
  stages: [
    { duration: '15s', target: 30 }, // Tăng tải lên 30 VU
    { duration: '45s', target: 60 }, // Đẩy lên 60 VU
    { duration: '45s', target: 60 }, // Duy trì ổn định 60 VU trong 45s
    { duration: '15s', target: 0 },  // Hạ tải về 0
  ],
  insecureSkipTLSVerify: true,
  thresholds: THRESHOLDS.standard,
};

const paramsWithExpected = (tag) => ({
  headers: DEFAULT_HEADERS,
  tags: { name: tag },
  responseCallback: http.expectedStatuses(200, 401, 404),
});

export default function () {
  const industries = ['CONSTRUCTION', 'TECHNOLOGY', 'LOGISTICS', 'FOOD_BEVERAGE', 'FINANCE'];
  const randomIndustry = industries[Math.floor(Math.random() * industries.length)];

  // 1. Tìm kiếm doanh nghiệp theo ngành nghề
  const resSearch = http.get(
    `${BASE_URL}/b2b-networking/api/b2b/companies?industry=${randomIndustry}&page=1&pageSize=20`,
    paramsWithExpected('03_B2B_Company_Directory')
  );

  check(resSearch, {
    'Directory response status < 500': (r) => r.status < 500,
  });

  sleep(0.5);

  // 2. Tra cứu nhu cầu Cung - Cầu (Supply & Demand feed)
  const resNeeds = http.get(
    `${BASE_URL}/b2b-networking/api/b2b/needs?type=SUPPLY&page=1&pageSize=10`,
    paramsWithExpected('03_B2B_SupplyDemand_Feed')
  );

  check(resNeeds, {
    'Supply/Demand status < 500': (r) => r.status < 500,
  });

  sleep(1);
}
