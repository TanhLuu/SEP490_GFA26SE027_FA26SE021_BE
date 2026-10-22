import http from 'k6/http';
import { check, fail, sleep } from 'k6';
import { Trend, Rate, Counter } from 'k6/metrics';
import { randomBytes } from 'k6/crypto';

const base = (__ENV.LOAD_BASE_URL || '').replace(/\/$/, '');
const localHost = /^https?:\/\/(localhost|127\.0\.0\.1|\[::1\])(?::\d+)?$/.test(base);
const dockerHost = __ENV.LOAD_DOCKER === '1' && /^https?:\/\/host\.docker\.internal(?::\d+)?$/.test(base);
if (__ENV.BIZCONNECT_ENVIRONMENT !== 'Development' ||
    !(localHost || dockerHost)) {
  throw new Error('Chỉ cho phép origin Gateway localhost ở Development.');
}
const fixture = JSON.parse(open(__ENV.LOAD_FIXTURE_FILE || './fixture.local.json'));
const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
if (fixture.testOnly !== true || !guid.test(fixture.tenantId)) throw new Error('Cần fixture hiệp hội test được chỉ định.');
if (!__ENV.LOAD_EMAIL || !__ENV.LOAD_PASSWORD) throw new Error('Thiếu tài khoản kiểm thử qua biến môi trường.');
const vus = Number(__ENV.LOAD_VUS || 5);
if (!Number.isInteger(vus) || vus < 1 || vus > 20) throw new Error('Chỉ cho phép 1–20 VU cho máy dev.');
const payment = __ENV.LOAD_PAYMENT === '1';
const ai = __ENV.LOAD_AI === '1';
const freshMatching = __ENV.LOAD_MATCHING_AI === '1';
if (payment && (!guid.test(fixture.invoiceId) || __ENV.LOAD_PAYMENT_PROVIDER_CONFIRMED !== 'LOCAL_SIMULATOR')) {
  throw new Error('Thanh toán yêu cầu hóa đơn test và xác nhận provider giả lập cục bộ.');
}
if (ai && !__ENV.LOAD_AI_QUESTION) throw new Error('Cần câu hỏi kiểm thử theo tài liệu hiệp hội.');
if (freshMatching && !guid.test(fixture.needId)) throw new Error('Cần bài B2B test để chạy ghép AI mới.');
const ok = new Rate('business_success');
const completed = new Counter('business_completed');
const authLatency = new Trend('login_latency', true);
const authOk = new Rate('login_success');
const feedLatency = new Trend('feed_latency', true);
const b2bLatency = new Trend('b2b_latency', true);
const recommendationsLatency = new Trend('recommendations_latency', true);
const paymentLatency = new Trend('payment_latency', true);
const aiLatency = new Trend('ai_full_answer_latency', true);
const matchingLatency = new Trend('matching_ai_latency', true);
const aiOk = new Rate('ai_success');

export const options = {
  scenarios: {
    login: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'authentication', maxDuration: '45s' },
    business: { executor: 'constant-vus', vus, duration: __ENV.LOAD_DURATION || '2m', exec: 'business', gracefulStop: '30s' },
    ...(payment ? { payment: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'createPayment', maxDuration: '60s' } } : {}),
    ...(ai ? { ai: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'askAi', maxDuration: '120s' } } : {}),
    ...(freshMatching ? { matching: { executor: 'shared-iterations', vus: 1, iterations: 1, exec: 'matchAi', maxDuration: '120s' } } : {}),
  },
  thresholds: {
    business_success: ['rate==1'], business_completed: ['count>0'],
    login_success: ['rate==1'], login_latency: ['p(95)<500'],
    feed_latency: ['p(95)<500'], b2b_latency: ['p(95)<500'], recommendations_latency: ['p(95)<500'],
    ...(payment ? { payment_latency: ['p(95)<500'] } : {}),
    ...(ai || freshMatching ? { ai_success: ['rate==1'] } : {}),
  },
  summaryTrendStats: ['count', 'avg', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
  systemTags: ['status', 'method', 'name', 'scenario', 'expected_response'],
  setupTimeout: '45s',
};

function uuid() {
  const bytes = new Uint8Array(randomBytes(16)); bytes[6] = (bytes[6] & 15) | 64; bytes[8] = (bytes[8] & 63) | 128;
  const value = Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('');
  return `${value.slice(0,8)}-${value.slice(8,12)}-${value.slice(12,16)}-${value.slice(16,20)}-${value.slice(20)}`;
}
function json(response) { try { return response.json(); } catch { return null; } }
function params(token, name, extra = {}) {
  return { headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json', ...extra },
    tags: { name }, timeout: '30s', redirects: 0 };
}
function measure(response, metric, predicate = () => true) {
  metric.add(response.timings.duration);
  const valid = response.status === 200 && predicate(json(response));
  ok.add(valid); check(valid, { 'API trả dữ liệu hợp lệ': value => value });
  if (!valid) fail('Luồng kiểm thử lỗi; không in response hay token.');
  return json(response);
}

function authenticate() {
  const login = http.post(`${base}/iam/api/auth/login`, JSON.stringify({ email: __ENV.LOAD_EMAIL, password: __ENV.LOAD_PASSWORD,
    device: { identifier: `k6-${uuid()}`, name: 'Kiểm thử k6', platform: 'LOAD_TEST', browser: 'k6' } }),
    { headers: { 'Content-Type': 'application/json' }, tags: { name: 'login' }, redirects: 0, timeout: '30s' });
  authLatency.add(login.timings.duration);
  const credentials = json(login);
  const valid = login.status === 200 && Boolean(credentials?.accessToken) && !credentials.authenticationStatus;
  authOk.add(valid);
  if (!valid) fail('Đăng nhập không hoàn tất; không bỏ qua MFA hoặc rate limit.');
  return credentials;
}

export function setup() {
  const health = http.get(`${base}/health/ready`, { tags: { name: 'gateway_ready' }, timeout: '5s', redirects: 0 });
  if (health.status !== 200 || String(health.body).trim() !== 'Healthy') fail('Gateway chưa sẵn sàng hoặc origin đang trỏ vào Web.');
  const credentials = authenticate();
  const access = http.get(`${base}/iam/api/accounts/me/company-access`, params(credentials.accessToken, 'company_access'));
  const scope = json(access);
  if (access.status !== 200 || scope?.scopeType !== 'COMPANY' || !guid.test(scope.scopeId) ||
      !scope.roles?.some(role => role.code === 'BUSINESS_OWNER' && role.type === 'SYSTEM')) fail('IAM chưa xác nhận quyền Business của tài khoản.');
  return { token: credentials.accessToken, companyId: scope.scopeId, paymentRequestId: uuid() };
}

export function authentication() {
  const credentials = authenticate();
  const logout = http.post(`${base}/iam/api/auth/logout`, '{}', params(credentials.accessToken, 'login_test_logout'));
  if (logout.status !== 204 && logout.status !== 200) fail('Không kết thúc được phiên kiểm thử đăng nhập.');
}

export function teardown(data) {
  if (!data?.token) return;
  const response = http.post(`${base}/iam/api/auth/logout`, '{}', params(data.token, 'load_test_logout'));
  check(response, { 'Đóng phiên kiểm thử': r => r.status === 204 || r.status === 200 });
}

export function business(data) {
  const tenant = fixture.tenantId;
  measure(http.get(`${base}/community-event/api/tenants/${tenant}/content/feed?page=1&pageSize=20`, params(data.token, 'feed')), feedLatency, body => Array.isArray(body?.items));
  measure(http.get(`${base}/b2b-networking/api/tenants/${tenant}/b2b/needs?page=1&pageSize=20`, params(data.token, 'b2b_posts')), b2bLatency, body => Array.isArray(body?.items));
  measure(http.get(`${base}/b2b-networking/api/companies/${data.companyId}/b2b/recommendations?tenantId=${tenant}&page=1&pageSize=20`, params(data.token, 'stored_recommendations')), recommendationsLatency, body => Array.isArray(body?.items));
  completed.add(1); sleep(Number(__ENV.LOAD_THINK_SECONDS || 1));
}

export function createPayment(data) {
  measure(http.post(`${base}/billing-payment/api/billing/invoices/${fixture.invoiceId}/payment-intents`,
    JSON.stringify({ clientRequestId: data.paymentRequestId }), params(data.token, 'create_payment')), paymentLatency,
    body => typeof body?.paymentIntentId === 'string' || typeof body?.intent?.paymentIntentId === 'string');
}

export function askAi(data) {
  const path = `${base}/company-membership/api/companies/${data.companyId}/tenants/${fixture.tenantId}/ai/conversations`;
  const created = http.post(path, '{}', params(data.token, 'ai_conversation'));
  const conversation = json(created);
  if (created.status !== 200 || !guid.test(conversation?.conversationId)) { aiOk.add(false); fail('Không mở được hội thoại AI.'); }
  const config = params(data.token, 'ai_stream'); config.timeout = '100s';
  const answer = http.post(`${path}/${conversation.conversationId}/messages/stream`,
    JSON.stringify({ message: __ENV.LOAD_AI_QUESTION, clientRequestId: uuid() }), config);
  aiLatency.add(answer.timings.duration);
  const done = String(answer.body || '').split(/\r?\n\r?\n/).find(event => /^event: done\r?$/m.test(event));
  let result;
  try { result = JSON.parse(done?.split(/\r?\n/).find(line => line.startsWith('data: '))?.slice(6) || 'null'); } catch { result = null; }
  const valid = answer.status === 200 && !/^event: error\r?$/m.test(String(answer.body)) &&
    typeof result?.content === 'string' && result.content.trim().length > 0 && !['FAILED','CANCELLED'].includes(result.status);
  aiOk.add(valid); check(valid, { 'SSE có câu trả lời cuối hợp lệ': value => value });
  if (!valid) fail('AI chưa hoàn tất câu trả lời; HTTP 200 SSE không được tính là thành công.');
}

export function matchAi(data) {
  const config = params(data.token, 'matching_ai'); config.timeout = '100s';
  const response = http.post(`${base}/b2b-networking/api/companies/${data.companyId}/b2b/needs/${fixture.needId}/recommendations`, JSON.stringify({ tenantId: fixture.tenantId }), config);
  matchingLatency.add(response.timings.duration);
  const valid = response.status === 200 && Array.isArray(json(response)?.items);
  aiOk.add(valid); if (!valid) fail('Ghép đối tác AI chưa hoàn tất.');
}

export function handleSummary(summary) {
  const names = ['login_latency','login_success','feed_latency','b2b_latency','recommendations_latency','payment_latency','ai_full_answer_latency','matching_ai_latency','business_success','business_completed','ai_success','checks'];
  const metrics = Object.fromEntries(names.filter(name => summary.metrics[name]).map(name => [name, summary.metrics[name]]));
  const report = { environment: 'Development', fixture_kind: __ENV.LOAD_VERIFICATION_KIND || 'APPLICATION', vus,
    payment_enabled: payment, ai_enabled: ai, fresh_matching_enabled: freshMatching, metrics,
    notes: ['P95 nghiệp vụ so với 500 ms; AI đo riêng.', 'Login ở setup và một lần trong kịch bản riêng; mẫu ít chưa đại diện tải đăng nhập.', 'Không có mẫu thì không kết luận hiệu năng.'] };
  return { [__ENV.LOAD_REPORT || './summary.local.json']: JSON.stringify(report, null, 2),
    stdout: 'Đã ghi báo cáo tổng hợp; không ghi tài khoản, token hoặc response.\n' };
}
