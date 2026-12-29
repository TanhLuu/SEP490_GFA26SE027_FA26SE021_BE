// Do API can dang nhap: chi GET, cac man hinh Business Owner mo hang ngay. Moi VU nghi 1-3 giay nhu nguoi dung that.
import http from 'k6/http';
import exec from 'k6/execution';
import { sleep } from 'k6';
import { BASE_URL } from './config.js';
import { params, record, thresholds, summary, json } from './workload.js';
const T = __ENV.TENANT_ID, A = JSON.parse(open('/run/auth/accounts.json')), V = Number(__ENV.LOADTEST_VUS || 50);
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  scenarios: { member: { executor: 'ramping-vus', startVUs: 0, gracefulRampDown: '15s', stages: [{ duration: '10s', target: V }, { duration: __ENV.HOLD || '45s', target: V }, { duration: '5s', target: 0 }] } },
  thresholds: { ...thresholds(1000, 2500), 'http_req_duration{phase:workload}': ['avg<500', 'p(95)<1000', 'p(99)<2500'],
    ...Object.fromEntries(['TaiKhoan', 'ThongBao', 'ThongBaoChuaDoc', 'SuKien', 'BangTin', 'DanhBaB2B', 'BaiMuaBan', 'LichHen', 'HiepHoiCuaToi', 'QuyenLoi', 'HoaDon'].map(n => [`http_req_duration{name:${n}}`, ['avg<500']])) },
};
const co = b => b !== null && typeof b === 'object';
const viec = a => [
  ['TaiKhoan', '/iam/api/accounts/me'],
  ['ThongBao', '/notification/api/notifications/me?page=1&pageSize=20'],
  ['ThongBaoChuaDoc', '/notification/api/notifications/me/unread-count'],
  ['SuKien', `/community-event/api/tenants/${T}/events/available?page=1&pageSize=20`],
  ['BangTin', `/community-event/api/tenants/${T}/content/feed?page=1&pageSize=20`],
  ['DanhBaB2B', `/b2b-networking/api/tenants/${T}/b2b/companies?page=1&pageSize=20`],
  ['BaiMuaBan', `/b2b-networking/api/tenants/${T}/b2b/needs?page=1&pageSize=20`],
  ['LichHen', `/b2b-networking/api/companies/${a.companyId}/b2b/meetings?page=1&pageSize=20`],
  ['HiepHoiCuaToi', `/company-membership/api/companies/${a.companyId}/association-relationships`],
  ['QuyenLoi', `/company-membership/api/companies/${a.companyId}/tenants/${T}/membership-allowances`],
  ['HoaDon', `/billing-payment/api/billing/invoices?iamScopeType=COMPANY&iamScopeId=${a.companyId}&page=1&pageSize=20`],
];
export function setup() {
  const kq = A.map(a => {
    const r = http.post(BASE_URL + '/iam/api/auth/login', JSON.stringify({ email: a.email, password: __ENV.DEMO_PW }), params('login', null, 'setup'));
    const b = json(r); if (r.status !== 200 || !b || !b.accessToken) throw new Error('Dang nhap demo loi HTTP ' + r.status);
    return { companyId: a.companyId, t: b.accessToken, rt: b.refreshToken };
  });
  let loi = 0;
  for (const a of kq) for (const [n, u] of viec(a)) { const r = http.get(BASE_URL + u, params(n + '_thu', a.t, 'setup')); if (r.status !== 200) { loi++; console.error(n + ' HTTP ' + r.status + ' ' + String(r.body).slice(0, 160)); } }
  if (loi) throw new Error('Co ' + loi + ' API chua dung, khong chay tai');
  return kq;
}
export default function (d) {
  const a = d[(exec.vu.idInTest - 1) % d.length], ds = viec(a), [n, u] = ds[Math.floor(Math.random() * ds.length)];
  record(http.get(BASE_URL + u, params(n, a.t)), co, n); sleep(1 + Math.random() * 2);
}
export function teardown(d) { for (const a of d) http.post(BASE_URL + '/iam/api/auth/logout', JSON.stringify({ refreshToken: a.rt }), params('logout', a.t, 'setup')); }
export { summary as handleSummary };
