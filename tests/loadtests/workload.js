import http from 'k6/http';
import { check } from 'k6';
import { Rate } from 'k6/metrics';
import { BASE_URL } from './config.js';

// Secrets stay in environment variables or a gitignored fixture, never reports.
export const fixture = __ENV.LOADTEST_FIXTURE ? JSON.parse(open(__ENV.LOADTEST_FIXTURE)) : {};
export const tenantId = __ENV.TENANT_ID || fixture.tenantId || '';
export const businessSuccess = new Rate('business_success');
export const verify = __ENV.TEST_PROFILE === 'verify';
const requestedVus = Number(__ENV.LOADTEST_VUS || (verify ? 2 : 1000));
if (!Number.isInteger(requestedVus) || requestedVus < 1 || requestedVus > 1000) throw new Error('LOADTEST_VUS must be an integer from 1 to 1000.');
export const maxVus = verify ? Math.min(2, requestedVus) : requestedVus;

export function params(name, token, phase = 'workload') {
  return {
    headers: { Accept: 'application/json', 'Content-Type': 'application/json', ...(token ? { Authorization: 'Bearer ' + token } : {}) },
    tags: { name, phase }, timeout: '15s', redirects: 0,
    responseCallback: http.expectedStatuses(200),
  };
}
export function json(response) { try { return response.json(); } catch (_) { return null; } }
export const isPage = b => b && Array.isArray(b.items) && Number.isInteger(b.totalCount) && b.totalCount >= 0 && b.page === 1 && b.pageSize > 0;
export const isLanding = b => b && b.tenantId === tenantId && Array.isArray(b.events) && Array.isArray(b.articles);
export function assertResponse(response, validator, label) {
  if (response.status !== 200 || !validator(json(response)))
    throw new Error('Preflight failed: ' + label + '; HTTP ' + response.status + '. Check route, credentials, permissions and fixture. No load started.');
  return json(response);
}
export function record(response, validator, label) {
  const ok = response.status === 200 && !!validator(json(response));
  check(response, { [label]: () => ok });
  businessSuccess.add(ok, { name: label });
  return ok;
}
export function requireTenant() {
  if (!/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(tenantId) || /^0{8}-0{4}-0{4}-0{4}-0{12}$/.test(tenantId))
    throw new Error('Set TENANT_ID or fixture.tenantId to a real tenant GUID.');
}
export function readToken() {
  if (__ENV.ACCESS_TOKEN || fixture.accessToken) return __ENV.ACCESS_TOKEN || fixture.accessToken;
  if (__ENV.LOADTEST_EMAIL && __ENV.LOADTEST_PASSWORD) {
    const r = http.post(BASE_URL + '/iam/api/auth/login', JSON.stringify({ email: __ENV.LOADTEST_EMAIL, password: __ENV.LOADTEST_PASSWORD }), params('login', null, 'setup'));
    return assertResponse(r, b => b && typeof b.accessToken === 'string' && b.accessToken.length > 0, 'login (MFA requires ACCESS_TOKEN)').accessToken;
  }
  throw new Error('B2B requires ACCESS_TOKEN or LOADTEST_EMAIL + LOADTEST_PASSWORD with eligible company membership.');
}
export const urls = {
  landing: () => BASE_URL + '/community-event/api/public/tenants/' + tenantId + '/landing',
  articles: () => BASE_URL + '/community-event/api/public/tenants/' + tenantId + '/articles?page=1&pageSize=9',
  directory: () => BASE_URL + '/b2b-networking/api/tenants/' + tenantId + '/b2b/companies?page=1&pageSize=20',
};
export function setupReads(includeB2b = false) {
  requireTenant();
  const token = includeB2b ? readToken() : null;
  assertResponse(http.get(urls.landing(), params('landing_preflight', null, 'setup')), isLanding, 'public landing');
  assertResponse(http.get(urls.articles(), params('articles_preflight', null, 'setup')), isPage, 'public articles');
  if (includeB2b) assertResponse(http.get(urls.directory(), params('directory_preflight', token, 'setup')), isPage, 'B2B directory');
  return { token };
}
export function runRead(data, mode = 'mixed', includeB2b = false) {
  const r = Math.random();
  if (mode === 'directory' || (includeB2b && r < 0.3)) {
    record(http.get(urls.directory(), params('B2B_Directory', data.token)), isPage, 'B2B returns a valid page');
  } else if (mode === 'articles' || r < 0.7) {
    record(http.get(urls.articles(), params('Public_Articles')), isPage, 'Articles returns a valid page');
  } else {
    record(http.get(urls.landing(), params('Public_Landing')), isLanding, 'Landing returns the requested tenant');
  }
}
export function thresholds(p95 = 1000, p99 = 2500) {
  return {
    'http_req_duration{phase:workload}': ['p(95)<' + p95, 'p(99)<' + p99],
    'http_req_failed{phase:workload}': ['rate<0.01'],
    business_success: ['rate==1'], checks: ['rate==1'],
    'http_reqs{phase:workload}': ['count>0'],
  };
}
export function summary(data) {
  const metrics = data.metrics || {};
  const failed = Object.values(metrics).some(m => Object.values(m.thresholds || {}).some(t => !t.ok));
  const count = metrics.business_success && metrics.business_success.values;
  const samples = count ? (count.passes || 0) + (count.fails || 0) : 0;
  const status = samples === 0 ? 'NO_VALID_WORKLOAD' : failed ? 'FAILED' : 'PASSED_CONFIGURED_CHECKS';
  const report = {
    assessment: { status, testId: __ENV.TESTID || '', profile: __ENV.TEST_PROFILE || 'load',
      scope: __ENV.LOADTEST_SCOPE || 'See scenario source', businessSamples: samples,
      note: 'Passing checks does not establish system capacity, cache hit rate or distinct authenticated users.' },
    ...data,
  };
  // One machine-readable line for run-all.sh: workload requests, rate, latency, errors and peak VUs.
  const value = (name, stat) => (metrics[name] && metrics[name].values && metrics[name].values[stat]) || 0;
  const line = 'Metrics: requests=' + value('http_reqs{phase:workload}', 'count')
    + ' rps=' + value('http_reqs{phase:workload}', 'rate').toFixed(1)
    + ' p95_ms=' + value('http_req_duration{phase:workload}', 'p(95)').toFixed(0)
    + ' p99_ms=' + value('http_req_duration{phase:workload}', 'p(99)').toFixed(0)
    + ' error_pct=' + (value('http_req_failed{phase:workload}', 'rate') * 100).toFixed(2)
    + ' vus_max=' + value('vus_max', 'max');
  return {
    [__ENV.SUMMARY_PATH || 'test-run-summary.json']: JSON.stringify(report, null, 2),
    stdout: '\nResult: ' + status + '; business samples: ' + samples + '. Raw metrics saved to summary JSON.\n' + line + '\n',
  };
}
